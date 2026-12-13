using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>A snapshot of a reader's result. Only unblocked candidates may enter validation.</summary>
public sealed class Proposal
{
    /// <summary>Captures draft rows and any question that must be resolved by an operator.</summary>
    /// <param name="method">Source of the proposal.</param>
    /// <param name="rows">Untrusted candidates, including incomplete rows.</param>
    /// <param name="issue">Reason for manual review.</param>
    internal Proposal(ImportMethod method, IEnumerable<Draft> rows, string? issue = null)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(rows);
        Method = method;
        Rows = [.. rows];
        Issue = string.IsNullOrWhiteSpace(issue) ? null : issue;
    }

    /// <summary>Submits all rows from a recognized partner CSV for transactional validation.</summary>
    /// <param name="rows">Every parsed row in source order.</param>
    public static Proposal FromCsv(IEnumerable<Draft> rows) => new(ImportMethod.Csv, rows);

    /// <summary>Stops automatic processing and asks an operator to inspect the file.</summary>
    /// <param name="method">Reader that could not complete the extraction.</param>
    /// <param name="reason">Explanation for the operator.</param>
    public static Proposal Review(ImportMethod method, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(method, [], reason);
    }

    /// <summary>Records a technical failure without any publishable rows.</summary>
    /// <param name="method">Component that failed.</param>
    /// <param name="reason">Explanation for the operator.</param>
    public static Proposal Failure(ImportMethod method, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(method, [], reason) { Failed = true };
    }

    /// <summary>Gets the processing method.</summary>
    public ImportMethod Method { get; }

    /// <summary>Gets a stable snapshot of the draft.</summary>
    public ImmutableArray<Draft> Rows { get; }

    /// <summary>Gets the blocking question or failure reason.</summary>
    public string? Issue { get; }

    /// <summary>Gets whether processing terminated with a technical failure.</summary>
    public bool Failed { get; private init; }
}
