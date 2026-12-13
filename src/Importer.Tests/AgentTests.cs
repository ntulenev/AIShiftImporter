using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using Microsoft.Extensions.Options;
using Xunit;

namespace Importer.Tests;

public sealed class AgentTests
{
    [Fact]
    public async Task CancelledCsvNeverStartsParsingAsync()
    {
        using var http = new HttpClient(new Script([]));
        var agent = new RosterAgent(http, Options.Create(new AgentOptions()), new DirectoryStub(), new Ledger());
        var bytes = "employee_id,shift_date,start_time,end_time\nE104,2026-12-05,20:00,08:00"u8.ToArray();
        var job = new Job(Guid.NewGuid(), 1, new("shifts.csv", bytes));
        List<Evidence> trace = [];

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new RosterReader(agent).ReadAsync(job, trace, new CancellationToken(canceled: true)));
        Assert.Empty(trace);
    }

    [Fact]
    public async Task KnownCsvDoesNotCallModelAsync()
    {
        var proposal = await RunAsync("shifts.csv", []);
        Assert.Equal(ImportMethod.Csv, proposal.Method);
        Assert.Equal(2, proposal.Rows.Length);
    }

    [Fact]
    public async Task WorkbookReadsLegendAndVerifiesEmployeesAsync()
    {
        List<Evidence> trace = [];
        var result = await RunAsync("schedule.xlsx", trace,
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
        var result = await RunAsync("matrix.csv", [],
            ("lookup_employees", new { ids = new[] { "E104" } }),
            ("submit_roster", new { issue = "", evidence = "Night", rows = new[] { _row } }));
        Assert.NotNull(result.Issue);
    }

    [Fact]
    public async Task EmployeeNamesStayInTheLocalTraceAsync()
    {
        var script = new Script([
            ("lookup_employees", new { ids = new[] { "E104", "E104", "E999" } }),
            ("submit_roster", new { issue = "Unknown number", evidence = "Note", rows = Array.Empty<Draft>() })
        ]);
        using var http = new HttpClient(script);
        var agent = new RosterAgent(http, Options.Create(new AgentOptions { ApiKey = "test" }),
            new DirectoryStub(), new Ledger());
        var job = new Job(Guid.NewGuid(), 1, new("note.txt", "E104 and E999"u8.ToArray()));
        List<Evidence> trace = [];

        var result = await agent.ExtractAsync(job, trace, CancellationToken.None);

        Assert.Contains("E999", result.Issue);
        Assert.Contains(trace, step => step.Action == "lookup_employees" && step.Detail.Contains("E104 — Name"));
        var output = JsonSerializer.Deserialize<JsonElement>(script.LastToolResult!);
        Assert.Equal(2, output.EnumerateObject().Count());
        Assert.Equal("E104", Assert.Single(output.GetProperty("found").EnumerateArray()).GetString());
        Assert.Equal("E999", Assert.Single(output.GetProperty("missing").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task MissingDirectoryEntryBlocksCompletionAsync()
    {
        var result = await RunAsync("duty.txt", [],
            ("lookup_employees", new { ids = new[] { "E999" } }),
            ("submit_roster", new { issue = "", evidence = "Note", rows = new[] { _row } }));
        Assert.Contains("E999", result.Issue);
    }

    [Fact]
    public async Task AmbiguityIsRetainedForOperatorAsync()
    {
        var result = await RunAsync("matrix.csv", [],
            ("submit_roster", new { issue = "What does N mean?", evidence = "No legend.", rows = new Draft[0] }));
        Assert.Equal("What does N mean?", result.Issue);
    }

    [Fact]
    public async Task BrokenCsvDoesNotOfferAPartialScheduleAsync()
    {
        using var http = new HttpClient(new Script([]));
        var agent = new RosterAgent(http, Options.Create(new AgentOptions()), new DirectoryStub(), new Ledger());
        var bytes = "employee_id,shift_date,start_time,end_time\nE104,2026-12-05,20:00,08:00\n\nE207,?"u8.ToArray();
        var result = await new RosterReader(agent).ReadAsync(
            new(Guid.NewGuid(), 1, new("broken.csv", bytes)), [], CancellationToken.None);
        Assert.Contains("line 4", result.Issue);
        Assert.Empty(result.Rows);
    }

    [Fact]
    public async Task UnreadLegendBlocksPublicationAsync()
    {
        var result = await RunAsync("schedule.xlsx", [],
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
        var result = await RunAsync("duty.txt", [], ("lookup_employees", new { ids = new[] { "E104" } }));
        Assert.Contains("limit", result.Issue);
    }

    [Fact]
    public async Task ChargesEveryCallWhenTheAgentRequestsManualReviewAsync()
    {
        using var http = new HttpClient(new Script([
            ("lookup_employees", new { ids = new[] { "E104" } }),
            ("submit_roster", new { issue = "Unclear time", evidence = "Note", rows = Array.Empty<Draft>() })
        ]));
        var ledger = new Ledger();
        var agent = new RosterAgent(http, Options.Create(new AgentOptions { ApiKey = "test" }),
            new DirectoryStub(), ledger);
        var job = new Job(Guid.NewGuid(), 2, new("test.txt", "E104"u8.ToArray()));
        var result = await agent.ExtractAsync(job, [], CancellationToken.None);
        Assert.NotNull(result.Issue);
        Assert.Equal(246, ledger.Rows.Sum(row => row.Total));
        Assert.Equal(new TokenUsage(job.Id, 2, 1, "gpt-5.4-mini", 100, 23, 123), ledger.Rows[0]);
        Assert.Equal(2, ledger.Rows[1].Turn);
    }

    private static async Task<Proposal> RunAsync(string name, List<Evidence> trace,
        params (string Name, object Args)[] calls)
    {
        using var http = new HttpClient(new Script(calls));
        var agent = new RosterAgent(http, Options.Create(new AgentOptions { MaxTurns = calls.Length, ApiKey = "test" }),
            new DirectoryStub(), new Ledger());
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, name));
        return await new RosterReader(agent).ReadAsync(
            new(Guid.NewGuid(), 1, new(name, bytes)), trace, CancellationToken.None);
    }

    private sealed class Ledger : ITokenLedger
    {
        public Task RecordAsync(TokenUsage usage, CancellationToken ct)
        {
            Rows.Add(usage);
            return Task.CompletedTask;
        }

        internal List<TokenUsage> Rows { get; } = [];
    }

    private sealed class DirectoryStub : IEmployeeDirectory
    {
        public Task<Employee[]> LookupAsync(EmployeeNumber[] ids, CancellationToken ct) =>
            Task.FromResult(ids.Where(id => id.Value != "E999")
                .Select(id => new Employee(id, "Name", "Team")).ToArray());
    }

    private sealed class Script : HttpMessageHandler
    {
        internal Script((string Name, object Args)[] calls)
        {
            ArgumentNullException.ThrowIfNull(calls);
            _calls = calls;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
            var input = body.GetProperty("input");
            Assert.False(body.GetProperty("store").GetBoolean());
            Assert.Equal(1 + 2 * _index, input.GetArrayLength());
            if (_index > 0)
            {
                var previous = input[input.GetArrayLength() - 1];
                Assert.Equal("function_call_output", previous.GetProperty("type").GetString());
                LastToolResult = previous.GetProperty("output").GetString();
            }

            var (name, args) = _calls[_index++];
            return new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    status = "completed",
                    usage = new { input_tokens = 100, output_tokens = 23, total_tokens = 123 },
                    output = new[] { new
                    {
                        type = "function_call", call_id = $"id{_index}", name,
                        arguments = JsonSerializer.Serialize(args, JsonSerializerOptions.Web)
                    } }
                })
            };
        }

        internal string? LastToolResult { get; private set; }

        private readonly (string Name, object Args)[] _calls;
        private int _index;
    }

    private static readonly Draft _row = new("E104", "2026-12-19", "20:00", "08:00");
}
