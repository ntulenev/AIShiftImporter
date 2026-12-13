using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>A worker completion, operator correction or explicit rejection of one import.</summary>
public sealed class ImportDecision
{
    private ImportDecision(Guid id, int? attempt, Proposal? proposal, IEnumerable<Evidence> trace)
    {
        Id = id;
        Attempt = attempt;
        Proposal = proposal;
        Trace = [.. trace];
        RequestedEmployees = proposal is { Issue: null }
            ? [.. proposal.Rows.Select(r => r?.EmployeeId).Where(EmployeeNumber.IsValid)
                .Select(number => new EmployeeNumber(number!)).Distinct()]
            : [];
    }

    /// <summary>Associates a reader result with the exact job lease that produced it.</summary>
    /// <param name="job">Claimed import.</param>
    /// <param name="proposal">Completed reader result.</param>
    /// <param name="trace">Steps recorded during processing.</param>
    public static ImportDecision Complete(Job job, Proposal proposal, IEnumerable<Evidence> trace)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(trace);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(job.Attempt);
        return new(job.Id, job.Attempt, proposal, trace);
    }

    /// <summary>Requests validation of an operator's complete replacement schedule.</summary>
    /// <param name="id">Import awaiting review.</param>
    /// <param name="rows">Rows supplied by the operator.</param>
    /// <param name="error">Malformed request details, if any.</param>
    public static ImportDecision? Approve(Guid id, Draft[]? rows, out string? error)
    {
        if (rows is not { Length: > 0 and <= Roster.MAX_ROWS })
        {
            error = "Provide shifts to publish.";
            return null;
        }

        if (rows.Any(row => row?.EmployeeId?.Contains(char.MinValue) == true))
        {
            error = "Invalid employee number.";
            return null;
        }

        error = null;
        return new(id, null, new Proposal(ImportMethod.Manual, rows), [_review]);
    }

    /// <summary>Dismisses a pending file without replacing its source, draft or processing method.</summary>
    /// <param name="id">Import awaiting review.</param>
    public static ImportDecision Reject(Guid id) => new(id, null, null, [_review]);

    /// <summary>Checks the persisted state and rejects superseded leases and duplicate reviews.</summary>
    /// <param name="stage">Current persisted stage.</param>
    /// <param name="attempt">Most recent claim number.</param>
    public bool CanApply(Stage stage, int attempt) => Attempt is { } lease
        ? stage == Stage.Processing && lease == attempt
        : stage == Stage.Pending;

    /// <summary>Gets the directory keys required to validate this decision.</summary>
    public ImmutableArray<EmployeeNumber> RequestedEmployees { get; }

    /// <summary>Gets the target import.</summary>
    public Guid Id { get; }

    internal int? Attempt { get; }
    internal Proposal? Proposal { get; }
    internal ImmutableArray<Evidence> Trace { get; }

    private static readonly Evidence _review = new("Operator", "Manual review");
}
