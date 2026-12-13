using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Captures an immutable operator request before validation.</summary>
public sealed class ReviewCommand
{
    private ReviewCommand(Guid id, bool reject, ImmutableArray<Draft> rows)
    {
        Id = id;
        Reject = reject;
        Rows = rows;
    }

    /// <summary>Requests rejection without replacement shifts.</summary>
    /// <param name="id">Pending import.</param>
    public static ReviewCommand Rejection(Guid id) => new(id, true, []);

    /// <summary>Requests publication of the complete corrected file.</summary>
    /// <param name="id">Pending import.</param>
    /// <param name="rows">Proposed corrections in the submitted order.</param>
    public static ReviewCommand Approval(Guid id, IReadOnlyList<Draft> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return new(id, false, [.. rows]);
    }

    /// <summary>Gets the target import.</summary>
    public Guid Id { get; }

    /// <summary>Gets whether the operator requested rejection.</summary>
    public bool Reject { get; }

    /// <summary>Gets the replacement rows.</summary>
    public ImmutableArray<Draft> Rows { get; }
}
