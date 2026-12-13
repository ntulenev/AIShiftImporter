using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>A worker completion, operator correction or explicit rejection of one import.</summary>
public abstract class ImportDecision
{
    private protected ImportDecision(Guid id, ImmutableArray<Evidence> trace)
    {
        Id = id;
        Trace = trace;
    }

    internal static ImportDecision Complete(Job job, Proposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        return new WorkerCompletion(job.Id, job.Attempt, proposal, job.Trace.Seal());
    }

    /// <summary>Requests validation of an operator's complete replacement schedule.</summary>
    /// <param name="id">Import awaiting review.</param>
    /// <param name="rows">Rows supplied by the operator.</param>
    public static ReviewDecisionResult Approve(Guid id, IReadOnlyList<Draft>? rows)
    {
        if (rows is not { Count: > 0 and <= Roster.MAX_ROWS })
        {
            return new("Provide shifts to publish.");
        }

        var correction = Proposal.Candidate(ImportMethod.Manual, rows);
        if (correction.Rows.Any(row => row?.EmployeeId?.Contains(char.MinValue) == true))
        {
            return new("Invalid employee number.");
        }

        return new(new OperatorApproval(id, correction, [_review]));
    }

    /// <summary>Dismisses a pending file without replacing its source, draft or processing method.</summary>
    /// <param name="id">Import awaiting review.</param>
    public static ImportDecision Reject(Guid id) =>
        new OperatorRejection(id, [_review]);

    /// <summary>Checks the persisted state and rejects superseded leases and duplicate reviews.</summary>
    /// <param name="stage">Current persisted stage.</param>
    /// <param name="attempt">Most recent claim number.</param>
    public virtual bool CanApply(Stage stage, AttemptNumber? attempt) => stage == Stage.Pending;

    /// <summary>Gets the directory keys required to validate this decision.</summary>
    public virtual ImmutableArray<EmployeeNumber> RequestedEmployees => [];

    /// <summary>Gets the target import.</summary>
    public Guid Id { get; }

    internal ImmutableArray<Evidence> Trace { get; }

    private static readonly Evidence _review = new("Operator", "Manual review");
}
