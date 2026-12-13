namespace AIShiftImporter.Models;

/// <summary>One model response, including usage even when a tool request is unusable.</summary>
/// <param name="Action">Requested operation or reason to stop.</param>
/// <param name="Label">Display name in the processing history.</param>
/// <param name="Tokens">Usage reported by the provider.</param>
public sealed record ModelStep(RosterAction Action, string Label, TokenCounts Tokens);
