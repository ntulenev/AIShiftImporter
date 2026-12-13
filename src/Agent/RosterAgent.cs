using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Agent;

/// <summary>Coordinates the bounded sequence of model requests, accounting and tool execution.</summary>
public sealed class RosterAgent : IRosterAgent
{
    /// <summary>Creates a coordinator for independent roster conversations.</summary>
    /// <param name="documents">Opens partner documents.</param>
    /// <param name="sessions">Starts one conversation per extraction.</param>
    /// <param name="options">Maximum model turns.</param>
    /// <param name="tools">Dispatches typed commands to roster tools.</param>
    /// <param name="usage">Accounts for each completed response before acting on it.</param>
    /// <param name="guard">Reserves an inference session before the first billable operation.</param>
    public RosterAgent(IRosterDocumentReader documents, IRosterSessionFactory sessions,
        IOptions<AgentLoopOptions> options, IRosterToolDispatcher tools, IModelUsageRecorder usage,
        IModelRunGuard guard)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(usage);
        ArgumentNullException.ThrowIfNull(guard);
        _guard = guard;
        _documents = documents;
        _sessions = sessions;
        _maxTurns = options.Value.MaxTurns;
        _description = options.Value.RunDescription ?? options.Value.Model;
        _tools = tools;
        _usage = usage;
    }

    /// <inheritdoc />
    public async Task<Proposal> ExtractAsync(IProcessingAttempt job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        ct.ThrowIfCancellationRequested();
        using var span = ImportTelemetry.Traces.StartActivity("agent.session");
        job.Trace.Append(new("Agent configuration", _description));
        var document = _documents.Open(job.File, job.Trace, ct);
        if (!await _guard.TryStartAsync(job, ct))
        {
            return Proposal.Review(ImportMethod.Agent, "A previous session may have run. Verify the source manually.");
        }

        var session = _sessions.Start(document);
        var context = new RosterToolContext(document, job.Trace);
        for (int turn = 1; turn <= _maxTurns; turn++)
        {
            ModelStep step;
            try
            {
                step = await session.NextAsync(ct);
            }
            catch (TokenLimitException error)
            {
                return Proposal.Review(ImportMethod.Agent, error.Message);
            }
            await _usage.RecordAsync(job, new(turn), step);
            var result = await _tools.ExecuteAsync(step, context, session, ct);
            if (result.Finished)
            {
                return result.Proposal;
            }
        }

        return Proposal.Review(ImportMethod.Agent, "Agent turn limit reached.");
    }

    private readonly IModelRunGuard _guard;
    private readonly IRosterDocumentReader _documents;
    private readonly IRosterSessionFactory _sessions;
    private readonly int _maxTurns;
    private readonly string _description;
    private readonly IRosterToolDispatcher _tools;
    private readonly IModelUsageRecorder _usage;
}
