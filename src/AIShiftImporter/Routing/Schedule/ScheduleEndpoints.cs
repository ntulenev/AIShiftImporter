using AIShiftImporter.Abstractions;
using AIShiftImporter.Transport;

namespace AIShiftImporter.Routing;

/// <summary>Projects a weekly calendar into the portal response.</summary>
internal static class ScheduleEndpoints
{
    internal static void MapSchedule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/schedule", async (DateOnly from, IScheduleReader store, CancellationToken ct) =>
        {
            var (employees, shifts, pending) = await store.WeekAsync(from, ct);
            return Results.Ok(ScheduleResponse.From(employees, shifts, pending));
        });
    }
}
