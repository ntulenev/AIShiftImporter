using System.Collections.Immutable;
using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Reads import history and the calendar in PostgreSQL.</summary>
public sealed class ImportQueries : IImportHistory, IImportDetails, IImportSource, IScheduleReader
{
    /// <summary>Connects to the host-owned pool.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    /// <param name="directory">Staff for the weekly schedule.</param>
    public ImportQueries(IPostgresPool pool, ICalendarDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(directory);
        _directory = directory;
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task<Import?> GetAsync(Guid id, CancellationToken ct)
    {
        await using var cmd = _pool.CreateCommand($"SELECT {COLUMNS},drafts,trace FROM imports WHERE id=$1");
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadImport(reader, true) : null;
    }

    /// <inheritdoc />
    public async Task<ImmutableArray<Import>> ListAsync(bool pending, int offset, CancellationToken ct)
    {
        await using var cmd = _pool.CreateCommand($"""
            SELECT {COLUMNS} FROM imports WHERE NOT $1 OR stage='Pending'
            ORDER BY created_at DESC,id LIMIT 50 OFFSET $2
            """);
        cmd.Parameters.AddWithValue(pending);
        cmd.Parameters.AddWithValue(offset);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        List<Import> jobs = [];
        while (await reader.ReadAsync(ct))
        {
            jobs.Add(ReadImport(reader, false));
        }

        return [.. jobs];
    }

    /// <inheritdoc />
    public async Task<Upload?> SourceAsync(Guid id, CancellationToken ct)
    {
        await using var cmd = _pool.CreateCommand("SELECT name,content FROM imports WHERE id=$1");
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetString(0), reader.GetFieldValue<byte[]>(1)) : null;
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

    private static Import ReadImport(NpgsqlDataReader reader, bool full) =>
        new((Guid)reader["id"], (string)reader["name"], (DateTime)reader["created_at"],
            (DateTime)reader["updated_at"], Enum.Parse<Stage>((string)reader["stage"]),
            ImportMethod.FromStorage((string)reader["method"]),
            (int)reader["shift_count"], reader["issue"] as string,
            full ? JsonSerializer.Deserialize<ImmutableArray<Draft>>((string)reader["drafts"]) : [],
            full ? JsonSerializer.Deserialize<ImmutableArray<Evidence>>((string)reader["trace"]) : []);

    private const string COLUMNS = "id,name,created_at,updated_at,stage,method,shift_count,issue";
    private readonly ICalendarDirectory _directory;
    private readonly IPostgresPool _pool;
}
