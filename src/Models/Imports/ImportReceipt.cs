namespace AIShiftImporter.Models;

/// <summary>A new or replayed receipt. A conflicting request has no accessible import ID.</summary>
/// <param name="Id">Stable polling ID for the accepted payload.</param>
public sealed record ImportReceipt(Guid? Id);
