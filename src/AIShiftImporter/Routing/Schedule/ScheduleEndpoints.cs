using AIShiftImporter.Abstractions;

namespace AIShiftImporter.Routing;

/// <summary>Projects a weekly calendar into the portal response.</summary>
internal static class ScheduleEndpoints
{
    internal static void MapSchedule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/schedule", async (DateOnly from, IImportQueries store, CancellationToken ct) =>
        {
            var (employees, shifts, pending) = await store.WeekAsync(from, ct);
            return Results.Ok(new
            {
                employees = employees.Select(e => new { id = e.Id.Value, e.Name, e.Team }),
                shifts = shifts.Select(s => new { employeeId = s.EmployeeId.Value, s.Start, s.End, s.ImportId }),
                pending
            });
        });
    }
}
