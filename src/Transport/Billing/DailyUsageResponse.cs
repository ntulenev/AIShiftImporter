using AIShiftImporter.Models;

namespace AIShiftImporter.Transport;

/// <summary>Billing totals for one UTC day.</summary>
/// <param name="Day">UTC date.</param>
/// <param name="Imports">Distinct imports.</param>
/// <param name="Calls">Model calls.</param>
/// <param name="Input">Known input tokens.</param>
/// <param name="Output">Known output tokens.</param>
/// <param name="Total">Total usage.</param>
/// <param name="Missing">Calls without a total.</param>
public sealed record DailyUsageResponse(DateOnly Day, long Imports, long Calls, long Input, long Output,
    long Total, long Missing)
{
    /// <summary>Maps one daily report into its public representation.</summary>
    /// <param name="usage">Aggregated token usage.</param>
    public static DailyUsageResponse From(DailyUsage usage) =>
        new(usage.Day, usage.Imports, usage.Calls, usage.Input, usage.Output, usage.Total, usage.Missing);
}
