using AIShiftImporter.Models;

namespace AIShiftImporter.Routing;

/// <summary>Manual resolution of a pending submission.</summary>
/// <param name="Reject">Dismiss without publishing.</param>
/// <param name="Rows">Complete replacement schedule for the file.</param>
internal sealed record Decision(bool Reject, IReadOnlyList<Draft>? Rows);
