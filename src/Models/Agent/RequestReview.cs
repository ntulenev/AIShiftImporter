namespace AIShiftImporter.Models;

/// <summary>A response that cannot be used to continue automatic processing.</summary>
/// <param name="Reason">Explanation for the operator.</param>
public sealed record RequestReview(string Reason) : RosterAction;
