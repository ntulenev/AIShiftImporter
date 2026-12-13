using System.Collections.Immutable;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Staff list available to the calendar query.</summary>
public interface ICalendarDirectory
{
    /// <summary>Lists all employees for the calendar.</summary>
    /// <param name="db">Open calendar connection.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<ImmutableArray<Employee>> AllAsync(NpgsqlConnection db, CancellationToken ct);
}
