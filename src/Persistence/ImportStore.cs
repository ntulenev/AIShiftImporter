using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Stores uploads, leases, review decisions and committed shifts in PostgreSQL.</summary>
public sealed partial class ImportStore : IEmployeeDirectory
{
    /// <summary>Connects to the host-owned pool.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    public ImportStore(NpgsqlDataSource pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        _pool = pool;
    }

    /// <summary>Applies the initial schema exactly once, including the demo staff directory.</summary>
    /// <param name="ct">Startup cancellation.</param>
    public async Task InitializeAsync(CancellationToken ct)
    {
        await using var db = await _pool.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var command = db.CreateCommand();
        command.CommandText = """
            SELECT pg_advisory_xact_lock(5176001);
            CREATE TABLE IF NOT EXISTS migrations (name text PRIMARY KEY);
            """;
        await command.ExecuteNonQueryAsync(ct);
        var assembly = typeof(ImportStore).Assembly;
        foreach (var script in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".sql")).Order())
        {
            command.CommandText = "INSERT INTO migrations VALUES ($1) ON CONFLICT DO NOTHING";
            command.Parameters.AddWithValue(script);
            int added = await command.ExecuteNonQueryAsync(ct);
            command.Parameters.Clear();
            if (added == 1)
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(script)!);
                command.CommandText = await reader.ReadToEndAsync(ct);
                await command.ExecuteNonQueryAsync(ct);
            }
        }

        await tx.CommitAsync(ct);
    }

    /// <summary>Durably queues one file before acknowledging it.</summary>
    /// <param name="file">Validated upload.</param>
    /// <param name="ct">Request cancellation.</param>
    public async Task<Guid> EnqueueAsync(Upload file, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        var id = Guid.CreateVersion7();
        await using var cmd = _pool.CreateCommand("INSERT INTO imports(id,name,content) VALUES ($1,$2,$3)");
        cmd.Parameters.AddWithValue(id);
        cmd.Parameters.AddWithValue(file.Name);
        cmd.Parameters.AddWithValue(file.Content);
        await cmd.ExecuteNonQueryAsync(ct);
        return id;
    }

    /// <summary>Reclaims expired work while skipping rows held by other workers.</summary>
    /// <param name="ct">Worker shutdown signal.</param>
    public async Task<Job?> ClaimAsync(CancellationToken ct)
    {
        const string SQL = """
            UPDATE imports SET attempt=attempt+1, lease_until=now()+interval '4 minutes', updated_at=now()
            WHERE id=(SELECT id FROM imports WHERE stage='Processing' AND (lease_until IS NULL OR lease_until<now())
                      ORDER BY created_at LIMIT 1 FOR UPDATE SKIP LOCKED)
            RETURNING id, attempt, name, content
            """;
        await using var cmd = _pool.CreateCommand(SQL);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetGuid(0), reader.GetInt32(1), new(reader.GetString(reader.GetOrdinal("name")),
                reader.GetFieldValue<byte[]>(reader.GetOrdinal("content"))))
            : null;
    }

    /// <summary>Reads one import without loading its binary payload.</summary>
    /// <param name="id">Polling identifier.</param>
    /// <param name="ct">Request cancellation.</param>
    public async Task<Import?> GetAsync(Guid id, CancellationToken ct)
    {
        await using var cmd = _pool.CreateCommand($"SELECT {COLUMNS},drafts,trace FROM imports WHERE id=$1");
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadImport(reader, true) : null;
    }

    /// <summary>Reads a page of history or unresolved cases.</summary>
    /// <param name="pending">Restrict to pending jobs.</param>
    /// <param name="offset">Number of jobs to skip.</param>
    /// <param name="ct">Request cancellation.</param>
    public async Task<List<Import>> ListAsync(bool pending, int offset, CancellationToken ct)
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

        return jobs;
    }

    /// <summary>Retrieves a report for manual inspection.</summary>
    /// <param name="id">Job identifier.</param>
    /// <param name="ct">Request cancellation.</param>
    public async Task<Upload?> SourceAsync(Guid id, CancellationToken ct)
    {
        await using var cmd = _pool.CreateCommand("SELECT name,content FROM imports WHERE id=$1");
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetString(0), reader.GetFieldValue<byte[]>(1)) : null;
    }

    /// <inheritdoc />
    public async Task<Employee[]> LookupAsync(EmployeeNumber[] ids, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ids);
        await using var db = await _pool.OpenConnectionAsync(ct);
        return await ReadEmployeesAsync(db, ids, ct);
    }

    /// <summary>Loads all staff and the shifts overlapping the calendar window.</summary>
    /// <param name="from">First visible day.</param>
    /// <param name="ct">Request cancellation.</param>
    public async Task<(Employee[] Employees, List<Shift> Shifts, long Pending)> WeekAsync(
        DateOnly from, CancellationToken ct)
    {
        await using var db = await _pool.OpenConnectionAsync(ct);
        var employees = await ReadEmployeesAsync(db, null, ct);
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
        return (employees, shifts, (long)(await cmd.ExecuteScalarAsync(ct))!);
    }

    private static async Task<Employee[]> ReadEmployeesAsync(NpgsqlConnection db, EmployeeNumber[]? ids,
        CancellationToken ct)
    {
        await using var cmd = db.CreateCommand();
        cmd.CommandText = ids is null
            ? "SELECT id,name,team FROM employees ORDER BY id"
            : "SELECT id,name,team FROM employees WHERE id=ANY($1) ORDER BY id FOR SHARE";
        if (ids is not null)
        {
            cmd.Parameters.AddWithValue(ids.Select(id => id.Value).ToArray());
        }

        List<Employee> staff = [];
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            staff.Add(new(new EmployeeNumber(reader.GetString(0)), reader.GetString(1), (string)reader["team"]));
        }

        return [.. staff];
    }

    private static Import ReadImport(NpgsqlDataReader reader, bool full) =>
        new((Guid)reader["id"], (string)reader["name"], (DateTime)reader["created_at"],
            (DateTime)reader["updated_at"], Enum.Parse<Stage>((string)reader["stage"]), (string)reader["method"],
            (int)reader["shift_count"], reader["issue"] as string,
            full ? JsonSerializer.Deserialize<Draft[]>((string)reader["drafts"])! : [],
            full ? JsonSerializer.Deserialize<Evidence[]>((string)reader["trace"])! : []);

    private const string COLUMNS = "id,name,created_at,updated_at,stage,method,shift_count,issue";
    private readonly NpgsqlDataSource _pool;
}
