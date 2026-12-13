using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using AIShiftImporter.Models;
using AIShiftImporter.OpenAI;
using AIShiftImporter.Persistence;
using FluentAssertions;
using Importer.Tests.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Importer.Tests.Benchmark;

[Trait("Category", "Integration")]
public sealed class BenchmarkTests
{
    [PostgresFact]
    public async Task RehearsalAsync()
    {
        var path = Path.Combine(Root(), "artifacts", "benchmark-check");
        Directory.CreateDirectory(path);
        await RunAsync(path, "baseline");
        await RunAsync(path, "dry");
    }

    [PostgresFact]
    public Task ReplayMeasuredDecisionsAsync() => CheckSampleAsync("");

    [PostgresFact]
    public Task ReplayFirstNumberedRunAsync() => CheckSampleAsync("first");

    [PostgresFact]
    public Task ReplaySecondNumberedRunAsync() => CheckSampleAsync("repeat");

    [PostgresFact]
    public Task ReplayHoldoutAsync() => CheckSampleAsync("holdout");

    [PostgresFact]
    public Task ReplayValidationAsync() => CheckSampleAsync("validation");

    private static async Task CheckSampleAsync(string sample)
    {
        var holdout = sample == "holdout";
        var root = Path.Combine(Root(), "evals");
        var captures = Path.Combine(root, "reports", BenchmarkExchange.MODEL,
            sample.Length == 0 ? "" : "v2", sample, "responses");
        var output = Directory.CreateDirectory(Path.Combine(Root(), "artifacts", "benchmark-replay", sample)).FullName;
        await RunAsync(output, "replay", captures, holdout);
        var actual = await DecisionsAsync(Path.Combine(output, "replay.json"));
        var expected = Path.Combine(root, "benchmark", holdout ? "holdout" : "", "expected.json");
        var truth = JsonNode.Parse(await File.ReadAllTextAsync(expected))!.AsArray();
        actual.Should().HaveCount(truth.Count);
        foreach (var item in truth)
        {
            var name = item!["file"]!.GetValue<string>();
            var result = actual.Single(r => r!["file"]!.GetValue<string>() == name)!;
            var stage = item["stage"]!.GetValue<string>();
            result["stage"]!.GetValue<string>().Should().Be(stage, name);
            var expectedRows = item["rows"]!.Deserialize<Draft[]>(Json)!;
            result["draft"]!.Deserialize<Draft[]>(Json).Should().BeEquivalentTo(expectedRows);
            result["published"]!.Deserialize<Draft[]>(Json).Should()
                .BeEquivalentTo(stage == "Imported" ? expectedRows : Array.Empty<Draft>());
        }
    }

    private static async Task<JsonArray> DecisionsAsync(string path)
    {
        var report = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        return report["documents"]!.AsArray();
    }

    [LiveBenchmarkFact]
    public async Task MeasureAsync()
    {
        Composition.EvaluationKey.Should().NotBeNullOrWhiteSpace();
        var sample = Composition.BenchmarkSample;
        var path = Directory.CreateDirectory(Path.Combine(Root(), "artifacts", "benchmark-v2", sample)).FullName;
        await using var marker = File.Open(Path.Combine(path, "started"), FileMode.CreateNew);
        await RunAsync(path, "baseline", holdout: sample == "holdout");
        await RunAsync(path, "live", holdout: sample == "holdout");
    }

    private static async Task RunAsync(string path, string mode, string? replay = null, bool holdout = false)
    {
        var input = Path.Combine(Root(), "evals", "benchmark", holdout ? "holdout" : "", "files");
        var files = Directory.GetFiles(input).Order(StringComparer.Ordinal).ToArray();
        files.Should().HaveCount(10);
        var live = mode == "live";
        var capture = live ? Directory.CreateDirectory(Path.Combine(path, "responses")).FullName : null;
        using var exchange = new BenchmarkExchange(capture);
        await using var host = new TestHost();
        await host.InitializeSchemaAsync();
        var settings = new AgentOptions
        {
            Model = BenchmarkExchange.MODEL,
            Enabled = mode != "baseline",
            ApiKey = live ? Composition.EvaluationKey : "offline"
        };
        await using var app = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton<IOptions<AgentOptions>>(Options.Create(settings));
            services.AddSingleton<IHttpClientFactory>(exchange);
        }));
        using var client = app.CreateClient();
        var pool = app.Services.GetRequiredService<IPostgresPool>();
        var report = new List<object>();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            var csv = name == "01-standard.csv";
            var bytes = await File.ReadAllBytesAsync(file);
            var responses = Array.Empty<BenchmarkTurn>();
            if (mode == "dry" && !csv)
            {
                responses = [new("offline", "completed", "submit_roster",
                    """{"issue":"Rehearsal","evidence":"Check","rows":[]}""", 100, 0, 20, 120)];
            }
            else if (replay is not null && !csv)
            {
                var json = await File.ReadAllTextAsync(Path.Combine(replay, name + ".json"));
                responses = JsonSerializer.Deserialize<BenchmarkTurn[]>(json, Json)!;
            }

            exchange.Begin(name, responses);
            var timer = Stopwatch.StartNew();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
            var job = await UploadAsync(client, name, bytes, timeout.Token);
            timer.Stop();
            var turns = exchange.Finish();
            var stage = job.GetProperty("stage").GetString();
            var method = job.GetProperty("method").GetString();
            var id = job.GetProperty("id").GetGuid();
            var published = await ReadPublishedAsync(pool, id);
            await CheckLedgerAsync(pool, id, turns);
            published.Count.Should().Be(job.GetProperty("count").GetInt32());
            if (mode is "dry" or "baseline" || csv)
            {
                stage.Should().Be(csv ? "Imported" : "Pending", name);
                method.Should().Be(csv ? "csv" : mode == "dry" ? "agent" : "manual", name);
            }

            report.Add(new
            {
                file = name,
                sha256 = Convert.ToHexString(SHA256.HashData(bytes)),
                stage,
                method,
                issue = job.GetProperty("issue"),
                draft = job.GetProperty("rows"),
                published,
                resolvedCitations = job.GetProperty("trace").EnumerateArray()
                    .Count(item => item.GetProperty("action").GetString() == "Source reference resolved"),
                normalizedTimes = job.GetProperty("trace").EnumerateArray()
                    .Count(item => item.GetProperty("action").GetString() == "Local times verified"),
                elapsedMs = Math.Round(timer.Elapsed.TotalMilliseconds, 1),
                calls = turns.Length,
                input = turns.Sum(t => t.Input),
                cached = turns.Sum(t => t.Cached),
                output = turns.Sum(t => t.Output),
                total = turns.Sum(t => t.Total),
                costUsd = turns.Sum(t => t.CostUsd)
            });
            var result = new { settings = settings.RunDescription, mode, documents = report };
            await File.WriteAllTextAsync(Path.Combine(path, mode + ".json"), JsonSerializer.Serialize(result, Json));
        }
    }

    private static async Task<JsonElement> UploadAsync(HttpClient client, string name, byte[] bytes, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", name } };
        using var response = await client.PostAsync("/api/imports", form, ct);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var location = response.Headers.Location!;
        while (true)
        {
            var job = await client.GetFromJsonAsync<JsonElement>(location, ct);
            if (job.GetProperty("status").GetString() != "in_progress")
            {
                return job;
            }

            await Task.Delay(100, ct);
        }
    }

    private static async Task<List<Draft>> ReadPublishedAsync(IPostgresPool pool, Guid id)
    {
        await using var cmd = pool.CreateCommand("""
            SELECT employee_id, to_char(starts,'YYYY-MM-DD'), to_char(starts,'HH24:MI'), to_char(ends,'HH24:MI'),
                   ends::date - starts::date
            FROM shifts WHERE import_id=$1 ORDER BY employee_id, starts
            """);
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<Draft>();
        while (await reader.ReadAsync())
        {
            var row = new Draft(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3));
            reader.GetInt32(4).Should().Be(string.CompareOrdinal(row.End, row.Start) < 0 ? 1 : 0);
            rows.Add(row);
        }

        return rows;
    }

    private static async Task CheckLedgerAsync(IPostgresPool pool, Guid id, BenchmarkTurn[] turns)
    {
        await using var cmd = pool.CreateCommand("""
            SELECT input_tokens,output_tokens,total_tokens FROM token_usage WHERE import_id=$1 ORDER BY attempt,turn
            """);
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync();
        foreach (var turn in turns)
        {
            (await reader.ReadAsync()).Should().BeTrue();
            reader.GetInt32(0).Should().Be(turn.Input);
            reader.GetInt32(1).Should().Be(turn.Output);
            reader.GetInt32(2).Should().Be(turn.Total);
        }

        (await reader.ReadAsync()).Should().BeFalse();
    }

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "evals", "benchmark")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("Missing benchmark corpus.");
    }

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
}
