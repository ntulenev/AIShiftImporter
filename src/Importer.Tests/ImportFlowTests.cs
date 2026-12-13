using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AIShiftImporter.Models;
using AIShiftImporter.Persistence;
using Importer.Tests.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Importer.Tests;

public sealed class ImportFlowTests
{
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

        var duplicate = await UploadAsync(client, "unknown.csv");
        await PollAsync(client, duplicate);
        using var overlap = await client.PostAsJsonAsync(duplicate + "/review", new { rows });
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        using var reject = await client.PostAsJsonAsync(duplicate + "/review", new { reject = true });
        Assert.Equal(HttpStatusCode.NoContent, reject.StatusCode);
        Assert.Equal("Rejected", (await PollAsync(client, duplicate)).GetProperty("stage").GetString());
        Assert.Equal(2, await CountShiftsAsync(client));

        var direct = await PollAsync(client, await UploadAsync(client, "shifts.csv"));
        Assert.Equal("ok", direct.GetProperty("status").GetString());
        Assert.Equal(2, direct.GetProperty("count").GetInt32());
        var fallback = await PollAsync(client, await UploadAsync(client, "duty.txt"));
        Assert.True(fallback.GetProperty("pending").GetBoolean());
    }

    [PostgresFact]
    public async Task ExpiredLeaseCannotOverwriteNewerResultAsync()
    {
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        using var client = host.CreateClient();
        var store = host.Services.GetRequiredService<ImportStore>();
        var db = host.Services.GetRequiredService<NpgsqlDataSource>();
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
        Assert.NotNull(await store.FinishAsync(id, 1, new("agent", [], "Stale result"), [], ct));
        Assert.Equal(Stage.Imported, (await store.GetAsync(id, ct))!.Stage);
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
