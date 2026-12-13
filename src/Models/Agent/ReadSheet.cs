namespace AIShiftImporter.Models;

/// <summary>Requests the contents of one worksheet.</summary>
/// <param name="Name">Worksheet name as shown in the index.</param>
public sealed record ReadSheet(string Name) : RosterAction;
