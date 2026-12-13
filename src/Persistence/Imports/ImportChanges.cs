using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Executes import row locks and updates within the caller's transaction.</summary>
public sealed class ImportChanges : IImportChanges
{
    /// <inheritdoc />
    public async Task<LockedImport?> LockAsync(NpgsqlConnection db, Guid id, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT stage, attempt FROM imports WHERE id=$1 FOR UPDATE";
        cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ImportStorageMapper.ReadLock(reader) : null;
    }

    /// <inheritdoc />
    public async Task SaveAsync(NpgsqlConnection db, Guid id, ImportTransition change, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE imports SET stage=$2, method=COALESCE($3,method), shift_count=$4, issue=$5,
                drafts=COALESCE($6::jsonb,drafts), trace=trace || $7::jsonb, updated_at=now(), lease_until=NULL
            WHERE id=$1
            """;
        cmd.Parameters.AddWithValue(id);
        ImportStorageMapper.BindChange(cmd, change);
        if (await cmd.ExecuteNonQueryAsync(ct) != 1)
        {
            throw new InvalidOperationException("The locked import was not updated.");
        }
    }
}
