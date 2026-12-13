namespace AIShiftImporter.Transport;

/// <summary>Operator response to a pending import.</summary>
/// <param name="Reject">Reject the entire file.</param>
/// <param name="Rows">Complete replacement schedule.</param>
public sealed record ReviewRequest(bool Reject, IReadOnlyList<DraftRequest>? Rows);
