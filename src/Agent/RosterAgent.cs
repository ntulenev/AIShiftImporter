using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Agent;

/// <summary>Coordinates a bounded sequence of model requests, local tools and evidence checks.</summary>
public sealed class RosterAgent : IRosterAgent
{
    /// <summary>Uses the configured model and the read-only staff directory.</summary>
    /// <param name="documents">Bounded access to input documents.</param>
    /// <param name="model">Starts a fresh conversation per document.</param>
    /// <param name="options">Model name and turn limit.</param>
    /// <param name="directory">Read-only staff lookup.</param>
    /// <param name="ledger">Usage accounting independent of publication.</param>
    public RosterAgent(IRosterDocumentReader documents, IRosterModel model, IOptions<AgentLoopOptions> options,
        IEmployeeDirectory directory, ITokenLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(ledger);
        _documents = documents;
        _model = model;
        _options = options.Value;
        _directory = directory;
        _ledger = ledger;
    }

    /// <inheritdoc />
    public async Task<Proposal> ExtractAsync(IProcessingAttempt job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        ct.ThrowIfCancellationRequested();
        var trace = job.Trace;
        var document = _documents.Open(job.File, trace, ct);
        var session = StartSession(document);
        var checks = new RosterEvidence();
        for (int turn = 1; turn <= _options.MaxTurns; turn++)
        {
            var step = await session.NextAsync(ct);
            var usage = new TokenUsage(job.Id, job.Attempt, new(turn), _options.Model, step.Tokens);
            await RecordUsageAsync(usage);
            string tokens = step.Tokens.Total?.ToString() ?? "Unreported";
            trace.Append(new($"Step {turn} · {_options.Model}", $"{step.Label} · {tokens} tokens"));

            switch (step.Action)
            {
                case ReadSheet sheet when document.IsWorkbook:
                    var worksheet = document.ReadSheet(sheet.Name);
                    var detail = worksheet is null ? "unknown sheet" : $"{worksheet.Rows.Length} rows";
                    trace.Append(new(step.Label, $"{sheet.Name} · {detail}"));
                    session.ReportSheet(worksheet);
                    break;
                case LookupEmployees lookup:
                    var matches = await _directory.LookupAsync(lookup.Numbers, ct);
                    var missing = checks.RecordLookup(lookup.Numbers, matches);
                    trace.Append(new(step.Label, DescribeLookup(matches, missing)));
                    session.ReportEmployees(matches.Select(employee => employee.Id), missing);
                    break;
                case SubmitRoster submission:
                    trace.Append(new("Source evidence", submission.Evidence));
                    return checks.Submit(submission.Rows, document.PersonnelNumbers(), document.Complete,
                        submission.Evidence, submission.Issue);
                case RequestReview review:
                    return Proposal.Review(ImportMethod.Agent, review.Reason);
                default:
                    return Proposal.Review(ImportMethod.Agent, "Unexpected tool for this document.");
            }
        }

        return Proposal.Review(ImportMethod.Agent, "Agent turn limit reached.");
    }

    private IRosterSession StartSession(RosterDocument document)
    {
        if (document.Image is { } image)
        {
            return _model.FromImage(image, document.MediaType!);
        }

        return document.IsWorkbook ? _model.FromWorkbook(document.SheetNames) : _model.FromText(document.Text!);
    }

    private async Task RecordUsageAsync(TokenUsage usage)
    {
        // A completed call remains billable even when the import deadline has just expired.
        using var write = new CancellationTokenSource(_writeTimeout);
        await _ledger.RecordAsync(usage, write.Token);
    }

    private static string DescribeLookup(IEnumerable<Employee> matches, IEnumerable<EmployeeNumber> missing)
    {
        var labels = matches.Select(employee => $"{employee.Id} — {employee.Name}")
            .Concat(missing.Select(number => $"{number} — not found"));
        return string.Join(", ", labels);
    }

    private static readonly TimeSpan _writeTimeout = TimeSpan.FromSeconds(10);
    private readonly IRosterModel _model;
    private readonly IRosterDocumentReader _documents;
    private readonly AgentLoopOptions _options;
    private readonly IEmployeeDirectory _directory;
    private readonly ITokenLedger _ledger;
}
