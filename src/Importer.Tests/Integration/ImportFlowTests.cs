using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using AIShiftImporter.Persistence;
using FluentAssertions;
using Importer.Tests.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Integration")]
public sealed class ImportFlowTests
{
    [PostgresFact]
    public async Task PublicationContextCannotEscapeOrCommitAfterCancellationAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var transactions = host.Services.GetRequiredService<IPublicationTransactions>();
        using var cancellation = new CancellationTokenSource();
        IPublicationCommands? captured = null;

        var operation = () => transactions.ExecuteAsync(async context =>
        {
            captured = context;
            await using var write = context.CreateCommand();
            write.CommandText = "INSERT INTO imports(id, name, content, stage) "
                + "VALUES (gen_random_uuid(),'cancel.txt','test','Pending')";
            await write.ExecuteNonQueryAsync(cancellation.Token);
            cancellation.Cancel();
            return PublicationResult.Committed;
        }, cancellation.Token);

        await operation.Should().ThrowAsync<OperationCanceledException>();
        var pool = host.Services.GetRequiredService<IPostgresPool>();
        await using var check = pool.CreateCommand("SELECT count(*) FROM imports");
        (await check.ExecuteScalarAsync()).Should().Be(0L);
        captured.Should().NotBeNull();
        FluentActions.Invoking(() => captured!.CreateCommand()).Should().Throw<InvalidOperationException>();
    }

    [PostgresFact]
    public async Task ConcurrentManualAndWorkerPublicationsRespectEmployeeOverlapAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var pool = host.Services.GetRequiredService<IPostgresPool>();
        var publisher = host.Services.GetRequiredService<IImportPublisher>();
        var details = host.Services.GetRequiredService<IImportDetails>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = deadline.Token;
        var worker = new Job(Guid.NewGuid(), new(1), new Upload("shift.csv", "test"u8));
        var manual = Guid.NewGuid();
        var independent = Guid.NewGuid();
        await using var seed = pool.CreateCommand("""
            INSERT INTO imports(id, name, content, stage, attempt, lease_until)
            VALUES ($1,'shift.csv','test','Processing',1,now() + interval '5 minutes'),
                   ($2,'review.txt','test','Pending',1,NULL),
                   ($3,'other.txt','test','Pending',1,NULL)
            """);
        seed.Parameters.AddWithValue(worker.Id);
        seed.Parameters.AddWithValue(manual);
        seed.Parameters.AddWithValue(independent);
        await seed.ExecuteNonQueryAsync(ct);
        var row = new Draft("E104", "2026-12-07", "08:00", "16:00");
        var first = worker.Complete(Proposal.FromCsv([row]));
        var second = ImportDecision.Approve(manual, [row with { Start = "09:00" }]).Decision!;
        var third = ImportDecision.Approve(independent, [row with { EmployeeId = "E825" }]).Decision!;

        // Release all three writers only after each has reached the publication lock.
        await using var db = await pool.OpenConnectionAsync(ct);
        await using var gate = await db.BeginTransactionAsync(ct);
        await using var block = db.CreateCommand();
        block.CommandText = "LOCK TABLE shifts IN SHARE MODE";
        await block.ExecuteNonQueryAsync(ct);
        var runs = new[] { first, second, third }.Select(item => publisher.FinishAsync(item, ct)).ToArray();
        await using var wait = db.CreateCommand();
        wait.CommandText = "SELECT count(*) FROM pg_locks WHERE relation='shifts'::regclass AND NOT granted";
        while ((long)(await wait.ExecuteScalarAsync(ct))! < runs.Length)
        {
            await Task.Delay(20, ct);
        }

        await gate.CommitAsync(ct);
        var results = await Task.WhenAll(runs);

        results[0].Succeeded.Should().BeTrue();
        results[2].Succeeded.Should().BeTrue();
        (await CountShiftsAsync(client)).Should().Be(2);
        var automatic = await details.GetAsync(worker.Id, ct);
        var reviewed = await details.GetAsync(manual, ct);
        new[] { automatic!.Stage, reviewed!.Stage }.Should().BeEquivalentTo(new[] { Stage.Imported, Stage.Pending });
        results[1].Succeeded.Should().Be(reviewed.Stage == Stage.Imported);
    }

    [PostgresFact]
    public async Task TransientLedgerFailureRetriesOnlyTheOriginalTurnAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var db = host.Services.GetRequiredService<IPostgresPool>();
        await using var setup = db.CreateCommand("""
            CREATE SEQUENCE usage_attempts;
            CREATE FUNCTION interrupt_usage() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF nextval('usage_attempts') = 1 THEN
                    RAISE EXCEPTION 'retry this write' USING ERRCODE = '40001';
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER interrupt_usage BEFORE INSERT ON token_usage
                FOR EACH ROW EXECUTE FUNCTION interrupt_usage();
            """);
        await setup.ExecuteNonQueryAsync();
        var ledger = host.Services.GetRequiredService<ITokenLedger>();
        var usage = new TokenUsage(Guid.NewGuid(), new(1), new(1), "test", new(4, 2, 6));

        await ledger.RecordAsync(usage, CancellationToken.None);
        await ledger.RecordAsync(usage, CancellationToken.None);

        await using var check = db.CreateCommand("SELECT sum(total_tokens) FROM token_usage WHERE import_id=$1");
        check.Parameters.AddWithValue(usage.ImportId);
        (await check.ExecuteScalarAsync()).Should().Be(6L);
    }

    [PostgresFact]
    public async Task FailedHistoryUpdateRollsBackTheEntireScheduleAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var db = host.Services.GetRequiredService<IPostgresPool>();
        var publisher = host.Services.GetRequiredService<IImportPublisher>();
        var details = host.Services.GetRequiredService<IImportDetails>();
        var ct = CancellationToken.None;
        var id = Guid.NewGuid();
        await using var seed = db.CreateCommand("""
            INSERT INTO imports(id, name, content, stage) VALUES ($1, 'manual.txt', 'note', 'Pending')
            """);
        seed.Parameters.AddWithValue(id);
        await seed.ExecuteNonQueryAsync(ct);
        await using var block = db.CreateCommand("""
            ALTER TABLE imports ADD CONSTRAINT block_publication CHECK (stage <> 'Imported')
            """);
        await block.ExecuteNonQueryAsync(ct);
        var decision = ImportDecision.Approve(id, [new("E104", "2026-12-07", "08:00", "16:00")]).Decision!;

        var publish = () => publisher.FinishAsync(decision, ct);

        var error = await publish.Should().ThrowExactlyAsync<PostgresException>();
        error.Which.ConstraintName.Should().Be("block_publication");
        (await CountShiftsAsync(client)).Should().Be(0);
        var unchanged = await details.GetAsync(id, ct);
        unchanged!.Stage.Should().Be(Stage.Pending);
        unchanged.Trace.Should().BeEmpty();
        unchanged.Rows.Should().BeEmpty();
        await using var unblock = db.CreateCommand("ALTER TABLE imports DROP CONSTRAINT block_publication");
        await unblock.ExecuteNonQueryAsync(ct);
        (await publisher.FinishAsync(decision, ct)).Succeeded.Should().BeTrue();
        (await CountShiftsAsync(client)).Should().Be(1);
    }

    [PostgresFact]
    public async Task MalformedUploadsDoNotCreateJobsAndUnknownImportsCannotBeReviewedAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        const string path = "/api/imports";
        using var plain = await client.PostAsync(path, new StringContent("Missing form"));
        plain.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var broken = new ByteArrayContent([1]);
        broken.Headers.ContentType = new("multipart/form-data");
        using var invalidForm = await client.PostAsync(path, broken);
        invalidForm.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        foreach (var (name, size) in new[] { ("empty.csv", 0), ("note.pdf", 1), ("large.csv", 4 * 1024 * 1024 + 1) })
        {
            using var form = new MultipartFormDataContent { { new ByteArrayContent(new byte[size]), "file", name } };
            using var response = await client.PostAsync(path, form);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, $"the file was {name}");
        }

        var missing = $"{path}/{Guid.NewGuid()}";
        using var status = await client.GetAsync(missing);
        using var source = await client.GetAsync(missing + "/source");
        status.StatusCode.Should().Be(HttpStatusCode.NotFound);
        source.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var empty = await client.PostAsJsonAsync(missing + "/review", new { rows = Array.Empty<Draft>() });
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var reject = await client.PostAsJsonAsync(missing + "/review", new { reject = true });
        reject.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await client.GetFromJsonAsync<JsonElement[]>(path)).Should().BeEmpty();
    }

    [PostgresFact]
    public async Task PartialReportsCannotConsumeAnotherCallsBreakdownAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var db = host.Services.GetRequiredService<IPostgresPool>();
        await using var seed = db.CreateCommand("""
            INSERT INTO token_usage(import_id, attempt, turn, model, input_tokens, output_tokens, total_tokens,
                                    recorded_at)
            SELECT gen_random_uuid(),1,1,'test',i,o,t,'2025-01-02 01:00+00'
            FROM (VALUES (100,NULL,NULL),(2,3,NULL),(8,9,10),(NULL,4,8),(10,4,16)) AS usage(i,o,t)
            """);
        await seed.ExecuteNonQueryAsync();
        var days = await client.GetFromJsonAsync<DailyUsage[]>("/api/billing?from=2025-01-02&to=2025-01-02");
        days.Should().ContainSingle().Which.Should().Be(new DailyUsage(new(2025, 1, 2), 5, 5, 12, 11, 39, 1));
    }

    [PostgresFact]
    public async Task DailyUsageCountsRetriesOncePerTurnAndSplitsAtUtcMidnightAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var db = host.Services.GetRequiredService<IPostgresPool>();
        await using var seed = db.CreateCommand("""
            INSERT INTO token_usage(import_id, attempt, turn, model, input_tokens, output_tokens, total_tokens,
                                    recorded_at)
            VALUES (gen_random_uuid(),1,1,'test',100,20,120,'2026-03-30 01:59:59+02'),
                   (gen_random_uuid(),1,1,'test',200,40,240,'2026-03-30 02:00:00+02')
            """);
        await seed.ExecuteNonQueryAsync();
        var days = await client.GetFromJsonAsync<DailyUsage[]>("/api/billing?from=2026-03-28&to=2026-03-30");
        days![0].Total.Should().Be(0);
        days[1].Total.Should().Be(120);
        days[2].Total.Should().Be(240);
        using var badRange = await client.GetAsync("/api/billing?from=2026-03-30&to=2026-03-28");
        badRange.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var tooLong = await client.GetAsync("/api/billing?from=2024-01-01&to=2025-01-01");
        tooLong.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var ledger = host.Services.GetRequiredService<ITokenLedger>();
        var reports = host.Services.GetRequiredService<IBillingReports>();
        var usage = new TokenUsage(Guid.NewGuid(), new(1), new(1), "test", new(90, 10, 100));
        var ct = CancellationToken.None;
        await ledger.RecordAsync(usage, ct);
        await ledger.RecordAsync(usage, ct);
        await ledger.RecordAsync(new(usage.ImportId, new(2), new(1), "test", usage.Tokens), ct);
        await ledger.RecordAsync(new(usage.ImportId, new(2), new(2), "test", new(null, null, null)), ct);
        await using var query = db.CreateCommand("""
            SELECT (recorded_at AT TIME ZONE 'UTC')::date FROM token_usage WHERE import_id=$1 LIMIT 1
            """);
        query.Parameters.AddWithValue(usage.ImportId);
        await using var reader = await query.ExecuteReaderAsync(ct);
        (await reader.ReadAsync(ct)).Should().BeTrue();
        var day = reader.GetFieldValue<DateOnly>(0);
        var actual = (await reports.ReadAsync(BillingPeriod.Create(day, day)!, ct)).Should().ContainSingle().Which;
        actual.Should().Be(new DailyUsage(day, 1, 3, 180, 20, 200, 1));
    }

    [PostgresFact]
    public async Task HostedWorkerAndReviewAreAtomicAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var settings = await client.GetFromJsonAsync<JsonElement>("/api/settings");
        settings.GetProperty("aiEnabled").GetBoolean().Should().BeFalse();

        var location = await UploadAsync(client, "unknown.csv");
        var job = await PollAsync(client, location);
        job.GetProperty("pending").GetBoolean().Should().BeTrue();
        job.GetProperty("status").GetString().Should().Be("failed");
        job.GetProperty("issue").GetString().Should().Contain("E999");
        (await CountShiftsAsync(client)).Should().Be(0);
        var originalFile = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "unknown.csv"));
        (await client.GetByteArrayAsync(location + "/source")).Should().Equal(originalFile);

        var rows = job.GetProperty("rows").Deserialize<Draft[]>(JsonSerializerOptions.Web)!;
        var review = location + "/review";
        using var invalid = await client.PostAsJsonAsync(review, new { rows });
        invalid.StatusCode.Should().Be(HttpStatusCode.Conflict);
        rows[1] = rows[1] with { EmployeeId = "E207" };
        var decisions = await Task.WhenAll(client.PostAsJsonAsync(review, new { rows }),
            client.PostAsJsonAsync(review, new { rows }));
        decisions.Should().ContainSingle(r => r.StatusCode == HttpStatusCode.NoContent);
        decisions.Should().ContainSingle(r => r.StatusCode == HttpStatusCode.Conflict);
        var resolved = await PollAsync(client, location);
        resolved.GetProperty("status").GetString().Should().Be("ok");
        resolved.GetProperty("method").GetString().Should().Be("manual");
        (await CountShiftsAsync(client)).Should().Be(2);
        var week = await client.GetFromJsonAsync<JsonElement>("/api/schedule?from=2026-12-07");
        week.GetProperty("employees")[0].GetProperty("id").GetString().Should().Be("E104");
        var first = week.GetProperty("shifts")[0];
        first.GetProperty("employeeId").GetString().Should().Be("E104");
        first.GetProperty("importId").GetGuid().Should().Be(job.GetProperty("id").GetGuid());

        var duplicate = await UploadAsync(client, "unknown.csv");
        var original = await PollAsync(client, duplicate);
        using var overlap = await client.PostAsJsonAsync(duplicate + "/review", new { rows });
        overlap.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var unchanged = await PollAsync(client, duplicate);
        JsonElement.DeepEquals(original, unchanged).Should().BeTrue();
        using var reject = await client.PostAsJsonAsync(duplicate + "/review", new { reject = true });
        reject.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var rejected = await PollAsync(client, duplicate);
        rejected.GetProperty("stage").GetString().Should().Be("Rejected");
        rejected.GetProperty("method").GetString().Should().Be("csv");
        JsonElement.DeepEquals(original.GetProperty("rows"), rejected.GetProperty("rows")).Should().BeTrue();
        (await CountShiftsAsync(client)).Should().Be(2);

        var direct = await PollAsync(client, await UploadAsync(client, "shifts.csv"));
        direct.GetProperty("status").GetString().Should().Be("ok");
        direct.GetProperty("count").GetInt32().Should().Be(2);
        var fallback = await PollAsync(client, await UploadAsync(client, "duty.txt"));
        fallback.GetProperty("pending").GetBoolean().Should().BeTrue();

        var pending = await client.GetFromJsonAsync<JsonElement[]>("/api/imports?pending=true");
        pending.Should().ContainSingle().Which.GetProperty("id").GetGuid()
            .Should().Be(fallback.GetProperty("id").GetGuid());
        var history = await client.GetFromJsonAsync<JsonElement[]>("/api/imports?offset=1");
        history!.Select(item => item.GetProperty("stage").GetString()).Should()
            .Equal("Imported", "Rejected", "Imported");
        history.Should().OnlyContain(item => item.GetProperty("trace").GetArrayLength() == 0);
    }

    [PostgresFact]
    public async Task DirectoryLookupCannotReadAllStaffWithANullFilterAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        var store = host.Services.GetRequiredService<IEmployeeDirectory>();
        await FluentActions.Awaiting(() => store.LookupAsync(null!, CancellationToken.None))
            .Should().ThrowExactlyAsync<ArgumentNullException>();
        (await store.LookupAsync([], CancellationToken.None)).Should().BeEmpty();
    }

    [PostgresFact]
    public async Task ExpiredLeaseCannotOverwriteNewerResultAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var publisher = host.Services.GetRequiredService<IImportPublisher>();
        var queries = host.Services.GetRequiredService<IImportDetails>();
        var db = host.Services.GetRequiredService<IPostgresPool>();
        var ct = CancellationToken.None;
        // Simulate a worker which has already claimed a job but stopped before writing a result.
        await using var seed = db.CreateCommand("""
            INSERT INTO imports(id, name, content, attempt, lease_until)
            VALUES (gen_random_uuid(),'lost.csv',$1,1,now()-interval '1 minute') RETURNING id
            """);
        var file = Path.Combine(AppContext.BaseDirectory, "shifts.csv");
        seed.Parameters.AddWithValue(await File.ReadAllBytesAsync(file));
        var id = (Guid)(await seed.ExecuteScalarAsync())!;
        var completed = await PollAsync(client, new Uri($"/api/imports/{id}", UriKind.Relative));
        completed.GetProperty("status").GetString().Should().Be("ok");
        var stale = new Job(id, new(1), new("shifts.csv", [1]));
        var decision = stale.Complete(Proposal.Review(ImportMethod.Agent, "Stale result"));
        (await publisher.FinishAsync(decision, ct)).Succeeded.Should().BeFalse();
        (await queries.GetAsync(id, ct))!.Stage.Should().Be(Stage.Imported);
    }

    [PostgresFact]
    public async Task ConcurrentDuplicateRequestsReturnOneReceiptAndConflictingPayloadIsRejectedAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("Idempotency-Key", "case-42");
        var receipts = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => UploadAsync(client, "shifts.csv")));
        receipts.Distinct().Should().ContainSingle();
        using var form = new MultipartFormDataContent { { new StringContent("changed"), "file", "shifts.csv" } };
        using var conflict = await client.PostAsync("/api/imports", form);
        conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var pool = host.Services.GetRequiredService<IPostgresPool>();
        await using var count = pool.CreateCommand("SELECT count(*) FROM imports");
        (await count.ExecuteScalarAsync()).Should().Be(1L);
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        (await UploadAsync(client, "shifts.csv")).Should().NotBe(receipts[0]);
    }

    [PostgresFact]
    public async Task QueuedWorkerContinuesTheUploadTraceAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var completed = new System.Collections.Concurrent.ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == ImportTelemetry.NAME,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = completed.Add
        };
        ActivitySource.AddActivityListener(listener);
        var receipt = await UploadAsync(client, "shifts.csv");
        await PollAsync(client, receipt);
        var worker = completed.Single(a => a.OperationName == "import.process"
            && receipt.ToString().EndsWith(a.GetTagItem("import.id")!.ToString()!, StringComparison.Ordinal));
        var trace = completed.Where(a => a.TraceId == worker.TraceId).ToArray();
        trace.Should().Contain(a => a.OperationName == "import.enqueue" && a.SpanId == worker.ParentSpanId);
        trace.Should().Contain(a => a.OperationName == "import.validate");
        trace.Should().Contain(a => a.OperationName == "import.publish");
    }

    [PostgresFact]
    public async Task ReclaimedWorkCannotStartASecondPaidSessionAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var pool = host.Services.GetRequiredService<IPostgresPool>();
        var guard = host.Services.GetRequiredService<IModelRunGuard>();
        await using var seed = pool.CreateCommand("""
            INSERT INTO imports(id, name, content, attempt, lease_until)
            VALUES (gen_random_uuid(),'lost.txt','test',1,now()+interval '1 minute') RETURNING id
            """);
        var id = (Guid)(await seed.ExecuteScalarAsync())!;
        var job = new Job(id, new(1), new("lost.txt", [1]));
        (await guard.TryStartAsync(job, CancellationToken.None)).Should().BeTrue();
        await using var reclaim = pool.CreateCommand("UPDATE imports SET attempt=2 WHERE id=$1");
        reclaim.Parameters.AddWithValue(id);
        await reclaim.ExecuteNonQueryAsync();
        var next = new Job(id, new(2), job.File);
        (await guard.TryStartAsync(next, CancellationToken.None)).Should().BeFalse();
    }

    [PostgresFact]
    public async Task CleanupPreservesActiveSourcesHistoryBillingAndReceiptAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("Idempotency-Key", "case-retention");
        var receipt = await UploadAsync(client, "shifts.csv");
        var before = await PollAsync(client, receipt);
        before.GetProperty("stage").GetString().Should().Be("Imported");
        var pool = host.Services.GetRequiredService<IPostgresPool>();
        var store = host.Services.GetRequiredService<ISourceRetention>();
        await using var seed = pool.CreateCommand("""
            UPDATE imports SET updated_at=now()-interval '31 days';
            INSERT INTO token_usage(import_id,attempt,turn,model,total_tokens)
            SELECT id,1,1,'test',123 FROM imports;
            INSERT INTO imports(id,name,content,stage,updated_at,lease_until)
            SELECT gen_random_uuid(),'old.txt','text',state,now()-interval '31 days',now()+interval '1 hour'
            FROM unnest(ARRAY['Processing','Pending','Rejected','Failed']) AS state;
            INSERT INTO imports(id,name,content,stage) VALUES (gen_random_uuid(),'new.txt','new','Rejected');
            """);
        await seed.ExecuteNonQueryAsync();

        (await store.ExpireAsync(30, CancellationToken.None)).Should().Be(3);
        (await store.ExpireAsync(30, CancellationToken.None)).Should().Be(0);
        var after = await client.GetFromJsonAsync<JsonElement>(receipt);
        after.GetProperty("sourceExpired").GetBoolean().Should().BeTrue();
        after.GetProperty("trace").GetRawText().Should().Be(before.GetProperty("trace").GetRawText());
        using var download = await client.GetAsync($"{receipt}/source");
        download.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await UploadAsync(client, "shifts.csv")).Should().Be(receipt);
        await using var counts = pool.CreateCommand("""
            SELECT count(content) FROM imports WHERE (SELECT sum(total_tokens) FROM token_usage)=123
                AND (SELECT count(*) FROM shifts)=2
            """);
        (await counts.ExecuteScalarAsync()).Should().Be(3L);
    }

    private static async Task<int> CountShiftsAsync(HttpClient client)
    {
        var calendar = await client.GetFromJsonAsync<JsonElement>("/api/schedule?from=2026-12-07");
        return calendar.GetProperty("shifts").GetArrayLength();
    }

    private static async Task<Uri> UploadAsync(HttpClient client, string file)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, file));
        using var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", file } };
        using var response = await client.PostAsync("/api/imports", form);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("status").GetString().Should().Be("in_progress");
        response.Headers.Location!.ToString().Should().Be($"/api/imports/{body.GetProperty("id").GetGuid()}");
        return response.Headers.Location;
    }

    private static async Task<JsonElement> PollAsync(HttpClient client, Uri location)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (true)
        {
            var job = await client.GetFromJsonAsync<JsonElement>(location, timeout.Token);
            if (job.GetProperty("status").GetString() != "in_progress")
            {
                return job;
            }

            await Task.Delay(100, timeout.Token);
        }
    }
}
