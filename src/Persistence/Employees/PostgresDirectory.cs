using System.Collections.Immutable;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Reads employee records for the agent, calendar and publisher.</summary>
public sealed class PostgresDirectory : ICalendarDirectory, IPublicationDirectory, IEmployeeDirectory
{
    /// <summary>Uses the shared pool for standalone agent lookups.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    public PostgresDirectory(IPostgresPool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task<ImmutableArray<Employee>> LookupAsync(IReadOnlyCollection<EmployeeNumber> ids,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ids);
        await using var db = await _pool.OpenConnectionAsync(ct);
        return await ReadEmployeesAsync(db.CreateCommand(), ids, ct);
    }

    /// <inheritdoc />
    public Task<ImmutableArray<Employee>> AllAsync(NpgsqlConnection db, CancellationToken ct) =>
        ReadEmployeesAsync(db.CreateCommand(), null, ct);

    /// <inheritdoc />
    public Task<ImmutableArray<Employee>> LockMatchesAsync(IPublicationCommands db,
        IReadOnlyCollection<EmployeeNumber> ids, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return ReadEmployeesAsync(db.CreateCommand(), ids, ct);
    }

    private static async Task<ImmutableArray<Employee>> ReadEmployeesAsync(NpgsqlCommand command,
        IReadOnlyCollection<EmployeeNumber>? ids, CancellationToken ct)
    {
        await using var cmd = command;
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

    private readonly IPostgresPool _pool;
}
