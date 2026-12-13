using System.Collections.Immutable;
using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using AIShiftImporter.OpenAI;
using Microsoft.Extensions.Options;
using Xunit;

namespace Importer.Tests;

public sealed class AgentTests
{
    [Fact]
    public async Task AgentCanCompleteAnImportUsingOnlyTypedActionsAsync()
    {
        var model = new TypedModel();
        var ledger = new Ledger();
        var agent = new RosterAgent(Documents(), model, Options.Create(new AgentLoopOptions("fake", 2)),
            new DirectoryStub(), ledger);
        var job = new Job(Guid.NewGuid(), 1, new("note.txt", "E104 night shift"u8));

        var result = await agent.ExtractAsync(job, CancellationToken.None);

        Assert.Null(result.Issue);
        Assert.Equal("E104 night shift", model.Source);
        Assert.Equal(new EmployeeNumber("E104"), model.Confirmed);
        Assert.Equal(_row, Assert.Single(result.Rows));
        Assert.Equal(14, ledger.Rows.Sum(row => row.Tokens.Total));
    }

    [Fact]
    public void OrchestrationHasNoProviderOrFileFormatDependencies()
    {
        var references = typeof(RosterAgent).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(references, reference => reference.Name is "OpenAI" or "System.Net.Http"
            or "System.Text.Json" or "ExcelDataReader" or "Npgsql");
    }

    [Fact]
    public async Task CancelledCsvNeverStartsParsingAsync()
    {
        using var http = new Script([]);
        var agent = CreateAgent(http, Options.Create(new AgentOptions()), new DirectoryStub(), new Ledger());
        var bytes = "employee_id,shift_date,start_time,end_time\nE104,2026-12-05,20:00,08:00"u8.ToArray();
        var job = new Job(Guid.NewGuid(), 1, new("shifts.csv", bytes));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new RosterReader(new CsvRosterParser(), agent).ReadAsync(job, new CancellationToken(canceled: true)));
        Assert.Equal("Upload received", Assert.Single(job.Trace.Snapshot()).Action);
    }

    [Fact]
    public async Task KnownCsvDoesNotCallModelAsync()
    {
        var (proposal, _) = await RunAsync("shifts.csv");
        Assert.Equal(ImportMethod.Csv, proposal.Method);
        Assert.Equal(2, proposal.Rows.Length);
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
                rows = new[] { _row, _row with { EmployeeId = "E207", Date = "2026-12-20" } }
            }));
        Assert.Null(result.Issue);
        Assert.Equal(2, result.Rows.Length);
        Assert.Contains(trace, e => e.Action == "lookup_employees" && e.Detail.Contains("E207"));
        Assert.Equal(2, trace.Count(e => e.Action == "table_read"));
    }

    [Fact]
    public async Task CannotSilentlySkipEmployeeEvenWhenModelClaimsSuccessAsync()
    {
        var (result, _) = await RunAsync("matrix.csv",
            ("lookup_employees", new { ids = new[] { "E104" } }),
            ("submit_roster", new { issue = "", evidence = "Night", rows = new[] { _row } }));
        Assert.NotNull(result.Issue);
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
        var job = new Job(Guid.NewGuid(), 1, new("note.txt", "E104 and E999"u8.ToArray()));

        var result = await agent.ExtractAsync(job, CancellationToken.None);

        Assert.Contains("E999", result.Issue);
        Assert.Contains(job.Trace.Snapshot(),
            step => step.Action == "lookup_employees" && step.Detail.Contains("E104 — Name"));
        var output = JsonSerializer.Deserialize<JsonElement>(http.LastToolResult!);
        Assert.Equal(2, output.EnumerateObject().Count());
        Assert.Equal("E104", Assert.Single(output.GetProperty("found").EnumerateArray()).GetString());
        Assert.Equal("E999", Assert.Single(output.GetProperty("missing").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task MissingDirectoryEntryBlocksCompletionAsync()
    {
        var (result, _) = await RunAsync("duty.txt",
            ("lookup_employees", new { ids = new[] { "E999" } }),
            ("submit_roster", new { issue = "", evidence = "Note", rows = new[] { _row } }));
        Assert.Contains("E999", result.Issue);
    }

    [Fact]
    public async Task AmbiguityIsRetainedForOperatorAsync()
    {
        var (result, _) = await RunAsync("matrix.csv",
            ("submit_roster", new { issue = "What does N mean?", evidence = "No legend.", rows = new Draft[0] }));
        Assert.Equal("What does N mean?", result.Issue);
    }

    [Fact]
    public async Task BrokenCsvDoesNotOfferAPartialScheduleAsync()
    {
        using var http = new Script([]);
        var agent = CreateAgent(http, Options.Create(new AgentOptions()), new DirectoryStub(), new Ledger());
        var bytes = "employee_id,shift_date,start_time,end_time\nE104,2026-12-05,20:00,08:00\n\nE207,?"u8.ToArray();
        var result = await new RosterReader(new CsvRosterParser(), agent).ReadAsync(
            new Job(Guid.NewGuid(), 1, new("broken.csv", bytes)), CancellationToken.None);
        Assert.Contains("line 4", result.Issue);
        Assert.Empty(result.Rows);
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
        Assert.Contains("Missing sheets", result.Issue);
    }

    [Fact]
    public async Task RepeatedToolCallsStopAtBudgetAsync()
    {
        var (result, _) = await RunAsync("duty.txt", ("lookup_employees", new { ids = new[] { "E104" } }));
        Assert.Contains("limit", result.Issue);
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
        var job = new Job(Guid.NewGuid(), 2, new("test.txt", "E104"u8.ToArray()));
        var result = await agent.ExtractAsync(job, CancellationToken.None);
        Assert.NotNull(result.Issue);
        Assert.Equal(246, ledger.Rows.Sum(row => row.Tokens.Total));
        Assert.Equal(new TokenUsage(job.Id, 2, 1, "gpt-5.4-mini", new(100, 23, 123)), ledger.Rows[0]);
        Assert.Equal(2, ledger.Rows[1].Turn);
    }

    private static async Task<(Proposal, ImmutableArray<Evidence>)> RunAsync(string name,
        params (string Name, object Args)[] calls)
    {
        using var http = new Script(calls);
        var agent = CreateAgent(http, Options.Create(new AgentOptions { MaxTurns = calls.Length, ApiKey = "test" }),
            new DirectoryStub(), new Ledger());
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, name));
        var job = new Job(Guid.NewGuid(), 1, new(name, bytes));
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
        return new RosterAgent(Documents(), model, loop, directory, ledger);
    }

    private static readonly Draft _row = new("E104", "2026-12-19", "20:00", "08:00");
}
