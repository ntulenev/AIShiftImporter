namespace AIShiftImporter.Models;

/// <summary>Provider usage returned for a single model request.</summary>
/// <param name="ImportId">Job charged for the call.</param>
/// <param name="Attempt">Worker lease number.</param>
/// <param name="Turn">One-based step in this attempt.</param>
/// <param name="Model">Requested model.</param>
/// <param name="Input">Input tokens including cached input, if reported.</param>
/// <param name="Output">Output tokens including reasoning, if reported.</param>
/// <param name="Total">Provider total, or null when the response had no usage.</param>
public sealed record TokenUsage(Guid ImportId, int Attempt, int Turn, string Model,
    int? Input, int? Output, int? Total);
