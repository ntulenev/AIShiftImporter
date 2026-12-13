using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Logic;

/// <summary>Tries the partner contract first and delegates unfamiliar reports to the agent.</summary>
public sealed class RosterReader : IRosterReader
{
    /// <summary>Configures the direct parser and the agent fallback.</summary>
    /// <param name="parser">Parser for a recognized partner contract.</param>
    /// <param name="agent">Reader for nonstandard files.</param>
    public RosterReader(IStructuredRosterParser parser, IRosterAgent agent)
    {
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(agent);
        _parser = parser;
        _agent = agent;
    }

    /// <inheritdoc />
    public Task<Proposal> ReadAsync(IProcessingAttempt job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        ct.ThrowIfCancellationRequested();
        if (_parser.TryParse(job.File, job.Trace, ct) is { } result)
        {
            return Task.FromResult(result);
        }

        job.Trace.Append(new("Reader selection", "The file does not match the standard partner format."));
        return _agent.ExtractAsync(job, ct);
    }

    private readonly IStructuredRosterParser _parser;
    private readonly IRosterAgent _agent;
}
