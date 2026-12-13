using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Weekly calendar with its staff directory and pending count.</summary>
public interface IScheduleReader
{
    /// <summary>Loads all staff and the shifts overlapping the calendar window.</summary>
    /// <param name="from">First visible day.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<(ImmutableArray<Employee> Employees, ImmutableArray<Shift> Shifts, long Pending)> WeekAsync(
        DateOnly from, CancellationToken ct);
}
