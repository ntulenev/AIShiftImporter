using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using AIShiftImporter.Transport;

namespace AIShiftImporter.Routing;

/// <summary>Validates the UTC reporting range and returns daily token totals.</summary>
internal static class BillingEndpoints
{
    internal static void MapBilling(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/billing", BillingAsync);

    private static async Task<IResult> BillingAsync(DateOnly from, DateOnly to, IBillingReports ledger,
        CancellationToken ct)
    {
        if (BillingPeriod.Create(from, to) is not { } period)
        {
            return Results.BadRequest($"Select a period of 1 to {BillingPeriod.MAX_DAYS} days.");
        }

        return Results.Ok((await ledger.ReadAsync(period, ct)).Select(DailyUsageResponse.From));
    }
}
