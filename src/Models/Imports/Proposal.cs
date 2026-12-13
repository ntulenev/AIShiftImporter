using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>A snapshot of a reader's result. Only unblocked candidates may enter validation.</summary>
public sealed class Proposal
{
    /// <summary>Captures draft rows and any question that must be resolved by an operator.</summary>
    /// <param name="method">Source of the proposal.</param>
    /// <param name="rows">Untrusted candidates, including incomplete rows.</param>
    /// <param name="outcome">Whether to validate, review or fail the draft.</param>
    /// <param name="issue">Reason for manual review or failure.</param>
    private Proposal(ImportMethod method, IEnumerable<Draft> rows, ProposalOutcome outcome, string? issue)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(rows);
        Method = method;
        Rows = [.. rows];
        Outcome = outcome;
        Issue = issue;
    }

    internal static Proposal Candidate(ImportMethod method, IEnumerable<Draft> rows) =>
        new(method, rows, ProposalOutcome.Candidate, null);

    internal static Proposal ForReview(ImportMethod method, IEnumerable<Draft> rows, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(method, rows, ProposalOutcome.Review, reason);
    }

    /// <summary>Submits all rows from a recognized partner CSV for transactional validation.</summary>
    /// <param name="rows">Every parsed row in source order.</param>
    public static Proposal FromCsv(IEnumerable<Draft> rows) => Candidate(ImportMethod.Csv, rows);

    /// <summary>Stops automatic processing and asks an operator to inspect the file.</summary>
    /// <param name="method">Reader that could not complete the extraction.</param>
    /// <param name="reason">Explanation for the operator.</param>
    public static Proposal Review(ImportMethod method, string reason) => ForReview(method, [], reason);

    /// <summary>Records a technical failure without any publishable rows.</summary>
    /// <param name="method">Component that failed.</param>
    /// <param name="reason">Explanation for the operator.</param>
    public static Proposal Failure(ImportMethod method, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(method, [], ProposalOutcome.Failure, reason);
    }

    /// <summary>Gets the processing method.</summary>
    public ImportMethod Method { get; }

    /// <summary>Gets a stable snapshot of the draft.</summary>
    public ImmutableArray<Draft> Rows { get; }

    /// <summary>Gets the blocking question or failure reason.</summary>
    public string? Issue { get; }

    /// <summary>Gets the action permitted for this result.</summary>
    public ProposalOutcome Outcome { get; }
}
