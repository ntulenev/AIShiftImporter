using AIShiftImporter.Models;

namespace AIShiftImporter.Transport;

/// <summary>Operator response to a pending import.</summary>
/// <param name="Reject">Reject the entire file.</param>
/// <param name="Rows">Complete replacement schedule.</param>
public sealed record ReviewRequest(bool Reject, IReadOnlyList<DraftRequest?>? Rows)
{
    /// <summary>Maps the review payload to the corresponding operator request.</summary>
    /// <param name="id">Import selected by the operator.</param>
    public ReviewCommand ToCommand(Guid id) =>
        Reject ? ReviewCommand.Rejection(id) : ReviewCommand.Approval(id, ToDrafts());

    /// <summary>Preserves the row positions of incomplete corrections for validation.</summary>
    public IReadOnlyList<Draft> ToDrafts() =>
        Rows?.Select(row => row?.ToDraft() ?? new Draft("", "", "", "")).ToArray() ?? [];
}
