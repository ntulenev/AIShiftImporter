using System.Collections.Immutable;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Reads paged import history, single-import details and original attachments.</summary>
public sealed class ImportHistory : IImportHistory, IImportDetails, IImportSource
{
    /// <summary>Uses the shared import database.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    public ImportHistory(IPostgresPool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task<Import?> GetAsync(Guid id, CancellationToken ct)
    {
        await using var cmd = _pool.CreateCommand($"SELECT {COLUMNS},drafts,trace,content IS NULL AS expired FROM imports WHERE id=$1");
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ImportStorageMapper.ReadImport(reader, true) : null;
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
            jobs.Add(ImportStorageMapper.ReadImport(reader, false));
        }

        return [.. jobs];
    }

    /// <inheritdoc />
    public async Task<Upload?> SourceAsync(Guid id, CancellationToken ct)
    {
        await using var cmd = _pool.CreateCommand("SELECT name,content FROM imports WHERE id=$1 AND content IS NOT NULL");
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ImportStorageMapper.ReadSource(reader) : null;
    }

    private const string COLUMNS = "id,name,created_at,updated_at,stage,method,shift_count,issue";
    private readonly IPostgresPool _pool;
}
