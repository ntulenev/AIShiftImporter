using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Transport;

/// <summary>Weekly schedule and unresolved import count.</summary>
/// <param name="Employees">Directory entries.</param>
/// <param name="Shifts">Overlapping shifts.</param>
/// <param name="Pending">Number of unresolved imports.</param>
public sealed record ScheduleResponse(ImmutableArray<EmployeeResponse> Employees,
    ImmutableArray<ShiftResponse> Shifts, long Pending)
{
    /// <summary>Converts validated local intervals and directory keys for the portal.</summary>
    /// <param name="employees">Current staff directory.</param>
    /// <param name="shifts">Shifts overlapping the requested week.</param>
    /// <param name="pending">Number of pending imports.</param>
    public static ScheduleResponse From(IEnumerable<Employee> employees, IEnumerable<Shift> shifts, long pending) =>
        new([.. employees.Select(e => new EmployeeResponse(e.Id.Value, e.Name, e.Team))],
            [.. shifts.Select(s => new ShiftResponse(s.EmployeeId.Value, s.Start, s.End, s.ImportId))], pending);
}
