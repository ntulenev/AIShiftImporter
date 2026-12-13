using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>One bounded worksheet, with cells formatted for the reader.</summary>
/// <param name="Name">Original name.</param>
/// <param name="Rows">Cell text grouped by row in source order.</param>
public sealed record Worksheet(string Name, ImmutableArray<ImmutableArray<string>> Rows);
