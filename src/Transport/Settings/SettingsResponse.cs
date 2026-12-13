namespace AIShiftImporter.Transport;

/// <summary>Public portal capabilities.</summary>
/// <param name="AiEnabled">Whether model-assisted parsing is available.</param>
public sealed record SettingsResponse(bool AiEnabled);
