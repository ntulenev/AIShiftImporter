using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using AIShiftImporter.Persistence;
using Importer.Tests.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Importer.Tests;

public sealed class ImportFlowTests
{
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
        Assert.Equal(0, days![0].Total);
        Assert.Equal(120, days[1].Total);
        Assert.Equal(240, days[2].Total);
        using var badRange = await client.GetAsync("/api/billing?from=2026-03-30&to=2026-03-28");
        Assert.Equal(HttpStatusCode.BadRequest, badRange.StatusCode);
        using var tooLong = await client.GetAsync("/api/billing?from=2024-01-01&to=2025-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        var ledger = host.Services.GetRequiredService<ITokenLedger>();
        var reports = host.Services.GetRequiredService<IBillingReports>();
        var usage = new TokenUsage(Guid.NewGuid(), 1, 1, "test", new(90, 10, 100));
        var ct = CancellationToken.None;
        await ledger.RecordAsync(usage, ct);
        await ledger.RecordAsync(usage, ct);
        await ledger.RecordAsync(new(usage.ImportId, 2, 1, "test", usage.Tokens), ct);
        await ledger.RecordAsync(new(usage.ImportId, 2, 2, "test", new(null, null, null)), ct);
        await using var query = db.CreateCommand("""
            SELECT (recorded_at AT TIME ZONE 'UTC')::date FROM token_usage WHERE import_id=$1 LIMIT 1
            """);
        query.Parameters.AddWithValue(usage.ImportId);
        await using var reader = await query.ExecuteReaderAsync(ct);
        Assert.True(await reader.ReadAsync(ct));
        var day = reader.GetFieldValue<DateOnly>(0);
        var actual = Assert.Single(await reports.ReadAsync(BillingPeriod.Create(day, day)!, ct));
        Assert.Equal(new DailyUsage(day, 1, 3, 180, 20, 200, 1), actual);
    }

    [PostgresFact]
    public async Task HostedWorkerAndReviewAreAtomicAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var settings = await client.GetFromJsonAsync<JsonElement>("/api/settings");
        Assert.False(settings.GetProperty("aiEnabled").GetBoolean());

        var location = await UploadAsync(client, "unknown.csv");
        var job = await PollAsync(client, location);
        Assert.True(job.GetProperty("pending").GetBoolean());
        Assert.Equal("failed", job.GetProperty("status").GetString());
        Assert.Contains("E999", job.GetProperty("issue").GetString());
        Assert.Equal(0, await CountShiftsAsync(client));
        Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "unknown.csv")),
            await client.GetByteArrayAsync(location + "/source"));

        var rows = job.GetProperty("rows").Deserialize<Draft[]>(JsonSerializerOptions.Web)!;
        var review = location + "/review";
        using var invalid = await client.PostAsJsonAsync(review, new { rows });
        Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
        rows[1] = rows[1] with { EmployeeId = "E207" };
        var decisions = await Task.WhenAll(client.PostAsJsonAsync(review, new { rows }),
            client.PostAsJsonAsync(review, new { rows }));
        Assert.Single(decisions, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(decisions, r => r.StatusCode == HttpStatusCode.Conflict);
        var resolved = await PollAsync(client, location);
        Assert.Equal("ok", resolved.GetProperty("status").GetString());
        Assert.Equal("manual", resolved.GetProperty("method").GetString());
        Assert.Equal(2, await CountShiftsAsync(client));
        var week = await client.GetFromJsonAsync<JsonElement>("/api/schedule?from=2026-12-07");
        Assert.Equal("E104", week.GetProperty("employees")[0].GetProperty("id").GetString());
        var first = week.GetProperty("shifts")[0];
        Assert.Equal("E104", first.GetProperty("employeeId").GetString());
        Assert.Equal(job.GetProperty("id").GetGuid(), first.GetProperty("importId").GetGuid());

        var duplicate = await UploadAsync(client, "unknown.csv");
        var original = await PollAsync(client, duplicate);
        using var overlap = await client.PostAsJsonAsync(duplicate + "/review", new { rows });
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        var unchanged = await PollAsync(client, duplicate);
        Assert.True(JsonElement.DeepEquals(original, unchanged));
        using var reject = await client.PostAsJsonAsync(duplicate + "/review", new { reject = true });
        Assert.Equal(HttpStatusCode.NoContent, reject.StatusCode);
        var rejected = await PollAsync(client, duplicate);
        Assert.Equal("Rejected", rejected.GetProperty("stage").GetString());
        Assert.Equal("csv", rejected.GetProperty("method").GetString());
        Assert.True(JsonElement.DeepEquals(original.GetProperty("rows"), rejected.GetProperty("rows")));
        Assert.Equal(2, await CountShiftsAsync(client));

        var direct = await PollAsync(client, await UploadAsync(client, "shifts.csv"));
        Assert.Equal("ok", direct.GetProperty("status").GetString());
        Assert.Equal(2, direct.GetProperty("count").GetInt32());
        var fallback = await PollAsync(client, await UploadAsync(client, "duty.txt"));
        Assert.True(fallback.GetProperty("pending").GetBoolean());
    }

    [PostgresFact]
    public async Task DirectoryLookupCannotReadAllStaffWithANullFilterAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        var store = host.Services.GetRequiredService<IEmployeeDirectory>();
        await Assert.ThrowsAsync<ArgumentNullException>(() => store.LookupAsync(null!, CancellationToken.None));
        Assert.Empty(await store.LookupAsync([], CancellationToken.None));
    }

    [PostgresFact]
    public async Task ExpiredLeaseCannotOverwriteNewerResultAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var publisher = host.Services.GetRequiredService<IImportPublisher>();
        var queries = host.Services.GetRequiredService<IImportQueries>();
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
        Assert.Equal("ok", completed.GetProperty("status").GetString());
        var stale = new Job(id, 1, new("shifts.csv", [1]));
        var decision = stale.Complete(Proposal.Review(ImportMethod.Agent, "Stale result"));
        Assert.NotNull(await publisher.FinishAsync(decision, ct));
        Assert.Equal(Stage.Imported, (await queries.GetAsync(id, ct))!.Stage);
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
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("in_progress", body.GetProperty("status").GetString());
        Assert.Equal($"/api/imports/{body.GetProperty("id").GetGuid()}", response.Headers.Location!.ToString());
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
