using System.Collections.Immutable;
using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.Documents;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using AIShiftImporter.OpenAI;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Component")]
public sealed class AgentTests
{
    [Fact]
    public async Task AgentCanCompleteAnImportUsingOnlyTypedActionsAsync()
    {
        var model = new TypedModel();
        var ledger = new Ledger();
        var agent = AgentFixture.Create(Documents(), model, Options.Create(new AgentLoopOptions("fake", 2)),
            new DirectoryStub(), ledger);
        var job = new Job(Guid.NewGuid(), new(1), new("note.txt", "E104 2026-12-19 20:00 to 08:00"u8));

        var result = await agent.ExtractAsync(job, CancellationToken.None);

        result.Issue.Should().BeNull();
        model.Source.Should().Be("E104 2026-12-19 20:00 to 08:00");
        model.Confirmed.Should().Be(new EmployeeNumber("E104"));
        result.Rows.Should().ContainSingle().Which.Should().Be(_row);
        ledger.Rows.Sum(row => row.Tokens.Total).Should().Be(14);
    }

    [Fact]
    public void OrchestrationHasNoProviderOrFileFormatDependencies()
    {
        var references = typeof(RosterAgent).Assembly.GetReferencedAssemblies();
        references.Select(reference => reference.Name).Should().NotIntersectWith(
            ["OpenAI", "System.Net.Http", "System.Text.Json", "ExcelDataReader", "Npgsql"]);
    }

    [Fact]
    public async Task CancelledCsvNeverStartsParsingAsync()
    {
        using var http = new Script([]);
        var agent = CreateAgent(http, Options.Create(new AgentOptions()), new DirectoryStub(), new Ledger());
        var bytes = "employee_id,shift_date,start_time,end_time\nE104,2026-12-05,20:00,08:00"u8.ToArray();
        var job = new Job(Guid.NewGuid(), new(1), new("shifts.csv", bytes));

        var reader = new RosterReader(new CsvRosterParser(), agent);
        await FluentActions.Awaiting(() => reader.ReadAsync(job, new CancellationToken(canceled: true)))
            .Should().ThrowAsync<OperationCanceledException>();
        job.Trace.Snapshot().Should().ContainSingle().Which.Action.Should().Be("Upload received");
    }

    [Fact]
    public async Task KnownCsvDoesNotCallModelAsync()
    {
        var (proposal, _) = await RunAsync("shifts.csv");
        proposal.Method.Should().Be(ImportMethod.Csv);
        proposal.Rows.Length.Should().Be(2);
    }

    [Fact]
    public async Task WorkbookReadsLegendAndVerifiesEmployeesAsync()
    {
        var (result, trace) = await RunAsync("schedule.xlsx",
            ("table_read", new { sheet = "Schedule" }),
            ("table_read", new { sheet = "Legend" }),
            ("lookup_employees", new { ids = new[] { "E104", "E207" } }),
            ("submit_roster", new
            {
                issue = "",
                evidence = "N indicates the start of a night shift.",
                rows = new[]
                {
                    new
                    {
                        employeeId = "E104", date = "2026-12-19", start = "20:00", end = "08:00",
                        evidence = new ShiftEvidence("Schedule", ["A3", "B3"], 0, "E104 | N")
                    },
                    new
                    {
                        employeeId = "E207", date = "2026-12-20", start = "20:00", end = "08:00",
                        evidence = new ShiftEvidence("Schedule", ["A4", "C4"], 0, "E207 | N")
                    }
                }
            }));
        result.Issue.Should().BeNull();
        result.Rows.Length.Should().Be(2);
        trace.Should().Contain(e => e.Action == "lookup_employees" && e.Detail.Contains("E207"));
        trace.Count(e => e.Action == "table_read").Should().Be(2);
    }

    [Fact]
    public async Task CannotSilentlySkipEmployeeEvenWhenModelClaimsSuccessAsync()
    {
        var (result, _) = await RunAsync("matrix.csv",
            ("lookup_employees", new { ids = new[] { "E104" } }),
            ("submit_roster", new { issue = "", evidence = "Night", rows = new[] { _row } }));
        result.Issue.Should().NotBeNull();
    }

    [Fact]
    public async Task EmployeeNamesStayInTheLocalTraceAsync()
    {
        using var http = new Script([
            ("lookup_employees", new { ids = new[] { "E104", "E104", "E999" } }),
            ("submit_roster", new { issue = "Unknown number", evidence = "Note", rows = Array.Empty<Draft>() })
        ]);
        var agent = CreateAgent(http, Options.Create(new AgentOptions { ApiKey = "test" }),
            new DirectoryStub(), new Ledger());
        var job = new Job(Guid.NewGuid(), new(1), new("note.txt", "E104 and E999"u8.ToArray()));

        var result = await agent.ExtractAsync(job, CancellationToken.None);

        result.Issue.Should().Contain("E999");
        job.Trace.Snapshot().Should().Contain(
            step => step.Action == "lookup_employees" && step.Detail.Contains("E104 — Name"));
        var output = JsonSerializer.Deserialize<JsonElement>(http.LastToolResult!);
        output.EnumerateObject().Count().Should().Be(2);
        output.GetProperty("found").EnumerateArray().Should().ContainSingle().Which.GetString().Should().Be("E104");
        output.GetProperty("missing").EnumerateArray().Should().ContainSingle().Which.GetString().Should().Be("E999");
    }

    [Fact]
    public async Task MissingDirectoryEntryBlocksCompletionAsync()
    {
        var (result, _) = await RunAsync("duty.txt",
            ("lookup_employees", new { ids = new[] { "E999" } }),
            ("submit_roster", new { issue = "", evidence = "Note", rows = new[] { _row } }));
        result.Issue.Should().Contain("E999");
    }

    [Fact]
    public async Task AmbiguityIsRetainedForOperatorAsync()
    {
        var (result, _) = await RunAsync("matrix.csv",
            ("submit_roster", new { issue = "What does N mean?", evidence = "No legend.", rows = new Draft[0] }));
        result.Issue.Should().Be("What does N mean?");
    }

    [Fact]
    public async Task BrokenCsvDoesNotOfferAPartialScheduleAsync()
    {
        using var http = new Script([]);
        var agent = CreateAgent(http, Options.Create(new AgentOptions()), new DirectoryStub(), new Ledger());
        var bytes = "employee_id,shift_date,start_time,end_time\nE104,2026-12-05,20:00,08:00\n\nE207,?"u8.ToArray();
        var result = await new RosterReader(new CsvRosterParser(), agent).ReadAsync(
            new Job(Guid.NewGuid(), new(1), new("broken.csv", bytes)), CancellationToken.None);
        result.Issue.Should().Contain("line 4");
        result.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task UnreadLegendBlocksPublicationAsync()
    {
        var (result, _) = await RunAsync("schedule.xlsx",
            ("table_read", new { sheet = "Schedule" }),
            ("lookup_employees", new { ids = new[] { "E104", "E207" } }),
            ("submit_roster", new
            {
                issue = "",
                evidence = "Schedule",
                rows = new[] { _row, _row with { EmployeeId = "E207" } }
            }));
        result.Issue.Should().Contain("Missing sheets");
    }

    [Fact]
    public async Task RepeatedToolCallsStopAtBudgetAsync()
    {
        var (result, _) = await RunAsync("duty.txt", ("lookup_employees", new { ids = new[] { "E104" } }));
        result.Issue.Should().Contain("limit");
    }

    [Fact]
    public async Task ChargesEveryCallWhenTheAgentRequestsManualReviewAsync()
    {
        using var http = new Script([
            ("lookup_employees", new { ids = new[] { "E104" } }),
            ("submit_roster", new { issue = "Unclear time", evidence = "Note", rows = Array.Empty<Draft>() })
        ]);
        var ledger = new Ledger();
        var agent = CreateAgent(http, Options.Create(new AgentOptions { ApiKey = "test" }),
            new DirectoryStub(), ledger);
        var job = new Job(Guid.NewGuid(), new(2), new("test.txt", "E104"u8.ToArray()));
        var result = await agent.ExtractAsync(job, CancellationToken.None);
        result.Issue.Should().NotBeNull();
        ledger.Rows.Sum(row => row.Tokens.Total).Should().Be(246);
        ledger.Rows[0].Should().Be(new TokenUsage(job.Id, new(2), new(1), "gpt-5.4-mini", new(100, 23, 123)));
        ledger.Rows[1].Turn.Should().Be(new TurnNumber(2));
    }

    [Theory]
    [InlineData(1, 5000, 0)]
    [InlineData(30000, 20, 1)]
    public async Task BudgetStopsBeforeAnotherCallAndRetainsBilledUsageAsync(int input, int output, int billed)
    {
        using var http = new Script([("lookup_employees", new { ids = new[] { "E104" } })]);
        var ledger = new Ledger();
        var agent = CreateAgent(http, Options.Create(new AgentOptions
        {
            ApiKey = "test",
            MaxInputTokens = input,
            MaxOutputTokens = output
        }), new DirectoryStub(), ledger);
        var job = new Job(Guid.NewGuid(), new(1), new("note.txt", "E104"u8));

        var proposal = await agent.ExtractAsync(job, CancellationToken.None);

        proposal.Outcome.Should().Be(ProposalOutcome.Review);
        proposal.Issue.Should().Contain("token budget");
        ledger.Rows.Should().HaveCount(billed);
    }

    private static async Task<(Proposal, ImmutableArray<Evidence>)> RunAsync(string name,
        params (string Name, object Args)[] calls)
    {
        using var http = new Script(calls);
        var agent = CreateAgent(http, Options.Create(new AgentOptions { MaxTurns = calls.Length, ApiKey = "test" }),
            new DirectoryStub(), new Ledger());
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, name));
        var job = new Job(Guid.NewGuid(), new(1), new(name, bytes));
        var result = await new RosterReader(new CsvRosterParser(), agent).ReadAsync(job, CancellationToken.None);
        return (result, job.Trace.Snapshot());
    }

    private static IRosterDocumentReader Documents() =>
        new RosterDocumentReader([new WorkbookFormat(), new ImageFormat(), new TextFormat()]);

    private static IRosterAgent CreateAgent(IHttpClientFactory http, IOptions<AgentOptions> options,
        IEmployeeDirectory directory, ITokenLedger ledger)
    {
        var model = new ResponsesModel(http, options, new ResponseDecoder());
        var loop = Options.Create(new AgentLoopOptions(options.Value.Model, options.Value.MaxTurns));
        return AgentFixture.Create(Documents(), model, loop, directory, ledger);
    }

    private static readonly Draft _row = new("E104", "2026-12-19", "20:00", "08:00");
}
