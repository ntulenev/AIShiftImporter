using AIShiftImporter.Models;

namespace AIShiftImporter.Transport;

/// <summary>Operator response to a pending import.</summary>
/// <param name="Reject">Reject the entire file.</param>
/// <param name="Rows">Complete replacement schedule.</param>
public sealed record ReviewRequest(bool Reject, IReadOnlyList<DraftRequest?>? Rows)
{
    /// <summary>Preserves the row positions of incomplete corrections for validation.</summary>
    public IReadOnlyList<Draft> ToDrafts() =>
        Rows?.Select(row => row?.ToDraft() ?? new Draft("", "", "", "")).ToArray() ?? [];
}
