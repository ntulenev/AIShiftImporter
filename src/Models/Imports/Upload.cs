namespace AIShiftImporter.Models;

/// <summary>Original upload retained for review.</summary>
/// <param name="Name">Base file name.</param>
/// <param name="Content">Unmodified attachment.</param>
public sealed record Upload(string Name, byte[] Content);
