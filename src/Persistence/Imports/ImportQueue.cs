using System.Diagnostics;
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
    public async Task<ImportReceipt> EnqueueAsync(Upload file, IdempotencyKey? key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        using var span = ImportTelemetry.Traces.StartActivity("import.enqueue", ActivityKind.Producer);
        var id = Guid.CreateVersion7();
        const string SQL = """
            INSERT INTO imports(id,name,content,request_key,content_hash,trace_parent)
            VALUES ($1,$2,$3,$4,sha256($3),$5)
            ON CONFLICT(request_key) DO UPDATE SET request_key=excluded.request_key
            WHERE imports.content_hash=excluded.content_hash AND imports.name=excluded.name
            RETURNING id
            """;
        await using var cmd = _pool.CreateCommand(SQL);
        cmd.Parameters.AddWithValue(id);
        cmd.Parameters.AddWithValue(file.Name);
        cmd.Parameters.AddWithValue(file.Content.ToArray());
        cmd.Parameters.AddWithValue(NpgsqlTypes.NpgsqlDbType.Text, (object?)key?.Value ?? DBNull.Value);
        cmd.Parameters.AddWithValue(NpgsqlTypes.NpgsqlDbType.Text, (object?)Activity.Current?.Id ?? DBNull.Value);
        return new(await cmd.ExecuteScalarAsync(ct) as Guid?);
    }

    /// <inheritdoc />
    public async Task<ClaimedJob?> ClaimAsync(CancellationToken ct)
    {
        if (ImportTelemetry.Ready.Enabled && Environment.TickCount64 >= _nextGauge)
        {
            await using var depth = _pool.CreateCommand("""
                SELECT count(*) FROM imports WHERE stage='Processing' AND (lease_until IS NULL OR lease_until<now())
                """);
            ImportTelemetry.Ready.Record((long)(await depth.ExecuteScalarAsync(ct))!);
            _nextGauge = Environment.TickCount64 + SAMPLE_INTERVAL_MS;
        }

        const string SQL = """
            UPDATE imports SET attempt=attempt+1, lease_until=now()+interval '4 minutes', updated_at=now()
            WHERE id=(SELECT id FROM imports WHERE stage='Processing' AND (lease_until IS NULL OR lease_until<now())
                      ORDER BY created_at LIMIT 1 FOR UPDATE SKIP LOCKED)
            RETURNING id, attempt, name, content, trace_parent, now()-created_at AS age
            """;
        await using var cmd = _pool.CreateCommand(SQL);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(ImportStorageMapper.ReadClaim(reader), reader["trace_parent"] as string, (TimeSpan)reader["age"])
            : null;
    }

    private const int SAMPLE_INTERVAL_MS = 10000;
    private long _nextGauge;
    private readonly IPostgresPool _pool;
}
