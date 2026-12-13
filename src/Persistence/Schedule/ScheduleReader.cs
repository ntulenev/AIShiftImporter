using System.Collections.Immutable;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Loads the weekly calendar, employee directory and pending count.</summary>
public sealed class ScheduleReader : IScheduleReader
{
    /// <summary>Connects to the host-owned pool.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    /// <param name="directory">Staff for the weekly schedule.</param>
    public ScheduleReader(IPostgresPool pool, ICalendarDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(directory);
        _directory = directory;
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task<(ImmutableArray<Employee> Employees, ImmutableArray<Shift> Shifts, long Pending)> WeekAsync(
        DateOnly from, CancellationToken ct)
    {
        await using var db = await _pool.OpenConnectionAsync(ct);
        var employees = await _directory.AllAsync(db, ct);
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT employee_id, starts, ends, import_id FROM shifts
            WHERE starts < $1::date + 7 AND ends > $1::date ORDER BY starts
            """;
        cmd.Parameters.AddWithValue(from);
        List<Shift> shifts = [];
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                shifts.Add(new(new EmployeeNumber(reader.GetString(0)), reader.GetDateTime(1),
                    (DateTime)reader["ends"], (Guid)reader["import_id"]));
            }
        }

        cmd.Parameters.Clear();
        cmd.CommandText = "SELECT count(*) FROM imports WHERE stage='Pending'";
        return (employees, [.. shifts], (long)(await cmd.ExecuteScalarAsync(ct))!);
    }

    private readonly ICalendarDirectory _directory;
    private readonly IPostgresPool _pool;
}
