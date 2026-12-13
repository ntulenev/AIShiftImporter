using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Import state held under the publication transaction's row lock.</summary>
/// <param name="Stage">Current stage.</param>
/// <param name="Attempt">Current attempt, absent before the first claim.</param>
public sealed record LockedImport(Stage Stage, AttemptNumber? Attempt);
