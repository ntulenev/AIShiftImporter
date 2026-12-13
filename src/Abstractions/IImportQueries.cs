using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Reads the import history, individual documents and the weekly calendar.</summary>
public interface IImportQueries
{
    /// <summary>Reads a page of history or unresolved cases.</summary>
    /// <param name="pending">Restrict to pending jobs.</param>
    /// <param name="offset">Number of jobs to skip.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<ImmutableArray<Import>> ListAsync(bool pending, int offset, CancellationToken ct);

    /// <summary>Reads one import without loading its binary payload.</summary>
    /// <param name="id">Polling identifier.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<Import?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Retrieves a report for manual inspection.</summary>
    /// <param name="id">Job identifier.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<Upload?> SourceAsync(Guid id, CancellationToken ct);

    /// <summary>Loads all staff and the shifts overlapping the calendar window.</summary>
    /// <param name="from">First visible day.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<(ImmutableArray<Employee> Employees, ImmutableArray<Shift> Shifts, long Pending)> WeekAsync(
        DateOnly from, CancellationToken ct);
}
