using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Queues new files and issues exclusive processing leases.</summary>
public sealed class ImportQueue : IImportInbox, IJobClaimer
{
    /// <summary>Uses the shared application pool.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    public ImportQueue(IPostgresPool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task<Guid> EnqueueAsync(Upload file, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        var id = Guid.CreateVersion7();
        await using var cmd = _pool.CreateCommand("INSERT INTO imports(id,name,content) VALUES ($1,$2,$3)");
        cmd.Parameters.AddWithValue(id);
        cmd.Parameters.AddWithValue(file.Name);
        cmd.Parameters.AddWithValue(file.Content.ToArray());
        await cmd.ExecuteNonQueryAsync(ct);
        return id;
    }

    /// <inheritdoc />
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
            ? new(reader.GetGuid(0), new AttemptNumber(reader.GetInt32(1)),
                new(reader.GetString(reader.GetOrdinal("name")),
                    reader.GetFieldValue<byte[]>(reader.GetOrdinal("content"))))
            : null;
    }

    private readonly IPostgresPool _pool;
}
