using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Reads daily token totals for the billing dashboard.</summary>
public interface IBillingReports
{
    /// <summary>Returns daily totals, including days without requests.</summary>
    /// <param name="period">Validated UTC reporting period.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<ImmutableArray<DailyUsage>> ReadAsync(BillingPeriod period, CancellationToken ct);
}
