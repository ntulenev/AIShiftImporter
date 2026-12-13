namespace AIShiftImporter.Transport;

/// <summary>An observable step on the processing timeline.</summary>
/// <param name="Action">Operation label.</param>
/// <param name="Detail">Recorded observation.</param>
public sealed record EvidenceResponse(string Action, string Detail);
