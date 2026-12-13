using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Decision carrying rows or an explanation of a failed extraction.</summary>
internal abstract class RosterSubmission : ImportDecision
{
    private protected RosterSubmission(Guid id, Proposal proposal, ImmutableArray<Evidence> trace) : base(id, trace)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        Proposal = proposal;
        RequestedEmployees = proposal.Outcome == ProposalOutcome.Candidate
            ? [.. proposal.Rows.OfType<Draft>().Select(row => row.EmployeeId)
                .Where(EmployeeNumber.IsValid).Select(number => new EmployeeNumber(number)).Distinct()]
            : [];
    }

    internal Proposal Proposal { get; }

    /// <inheritdoc />
    public override ImmutableArray<EmployeeNumber> RequestedEmployees { get; }
}
