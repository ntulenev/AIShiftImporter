using System.Diagnostics;
using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.Documents;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using AIShiftImporter.OpenAI;
using FluentAssertions;
using Importer.Tests.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Component")]
public sealed class EvaluationTests
{
    [Fact]
    public Task ReplayAsync() => EvaluateAsync(null, int.MaxValue);

    [Fact]
    public async Task LiveAsync()
    {
        if (!Composition.LiveEvaluation)
        {
            return;
        }

        Composition.EvaluationKey.Should().NotBeNullOrWhiteSpace();
        using var client = new EvaluationClient(Composition.EvaluationLimit("AI_EVAL_MAX_TOKENS"));
        await EvaluateAsync(client, Composition.EvaluationLimit("AI_EVAL_MAX_DOCUMENTS"));
    }

    private static async Task EvaluateAsync(IHttpClientFactory? live, int limit)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root.FullName, "evals", "datasets")))
        {
            root = root.Parent ?? throw new DirectoryNotFoundException("Missing evaluation corpus.");
        }

        var corpus = Path.Combine(root.FullName, "evals");
        var report = new List<object>();
        var errors = new List<string>();
        var files = Directory.GetFiles(Path.Combine(corpus, "expected"), "*.json")
            .Order(StringComparer.Ordinal).Take(limit);
        foreach (var path in files)
        {
            var expected = JsonSerializer.Deserialize<JsonElement>(await File.ReadAllTextAsync(path));
            var file = expected.GetProperty("file").GetString()!;
            var rows = expected.GetProperty("rows").Deserialize<Draft[]>(JsonSerializerOptions.Web)!;
            var stage = expected.GetProperty("stage").GetString();
            var replay = Path.Combine(corpus, "recorded-responses", Path.GetFileName(path));
            var calls = JsonSerializer.Deserialize<JsonElement[]>(await File.ReadAllTextAsync(replay))!;
            using var script = new Script([.. calls.Select(c =>
                (c.GetProperty("name").GetString()!, (object)c.GetProperty("args")))]);
            var settings = new AgentOptions { ApiKey = live is null ? "offline" : Composition.EvaluationKey };
            var model = new ResponsesModel(live ?? script, Options.Create(settings), new ResponseDecoder());
            var ledger = new Ledger();
            var directory = new DirectoryStub();
            var agent = AgentFixture.Create(new RosterDocumentReader(
                [new WorkbookFormat(), new ImageFormat(), new TextFormat()]), model,
                Options.Create(new AgentLoopOptions(settings.Model, settings.MaxTurns)), directory, ledger);
            var bytes = await File.ReadAllBytesAsync(Path.Combine(corpus, "datasets", file));
            var job = new Job(Guid.NewGuid(), new(1), new(Path.GetFileName(file), bytes));
            var timer = Stopwatch.StartNew();
            var proposal = await new RosterReader(new CsvRosterParser(), agent).ReadAsync(job, CancellationToken.None);
            var decision = job.Complete(proposal);
            var staff = await directory.LookupAsync(decision.RequestedEmployees, CancellationToken.None);
            var change = ImportTransition.Plan(decision, Stage.Processing, job.Attempt, staff).Change!;
            timer.Stop();
            var remaining = rows.ToList();
            var matches = proposal.Rows.Count(row => remaining.Remove(row));
            var exact = matches == rows.Length && matches == proposal.Rows.Length;
            var published = change.Stage == Stage.Imported;
            var wrong = published && (!exact || stage != nameof(Stage.Imported));
            if (!exact || change.Stage.ToString() != stage || (live is null && ledger.Rows.Count != calls.Length))
            {
                errors.Add($"{file} expected {stage}, got {change.Stage}, {matches}/{rows.Length} matched. {change.Issue}");
            }

            report.Add(new
            {
                file,
                expected = stage,
                actual = change.Stage.ToString(),
                matches,
                expectedRows = rows.Length,
                extracted = proposal.Rows.Length,
                falsePublication = wrong,
                published = change.Count,
                turns = ledger.Rows.Count,
                tokens = ledger.Rows.Any(row => row.Tokens.Total is null)
                    ? null : ledger.Rows.Sum(row => row.Tokens.Total),
                elapsedMs = timer.Elapsed.TotalMilliseconds
            });
        }

        report.Should().NotBeEmpty();
        var output = Directory.CreateDirectory(Path.Combine(root.FullName, "artifacts", "evals"));
        var name = live is null ? "offline.json" : "live.json";
        await File.WriteAllTextAsync(Path.Combine(output.FullName, name),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        errors.Should().BeEmpty();
    }
}
