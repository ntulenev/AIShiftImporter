namespace AIShiftImporter.Models;

/// <summary>Usage attributed to a UTC calendar day.</summary>
/// <param name="Day">Date of recording.</param>
/// <param name="Imports">Distinct jobs with model activity.</param>
/// <param name="Calls">Model responses received.</param>
/// <param name="Input">Known input tokens.</param>
/// <param name="Output">Known output tokens.</param>
/// <param name="Total">Total reported tokens including unsplit historical counts.</param>
/// <param name="Missing">Responses for which no token counts were reported.</param>
public sealed record DailyUsage(DateOnly Day, long Imports, long Calls,
    long Input, long Output, long Total, long Missing);
