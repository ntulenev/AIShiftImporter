namespace AIShiftImporter.Persistence;

/// <summary>Skips locked rows so concurrent cleanup workers can share the backlog.</summary>
/// <param name="pool">PostgreSQL connection pool.</param>
public sealed class SourceRetention(IPostgresPool pool) : ISourceRetention
{
    /// <inheritdoc />
    public async Task<int> ExpireAsync(int days, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);
        await using var cmd = pool.CreateCommand("""
            UPDATE imports SET content=NULL
            WHERE id IN (
                SELECT id FROM imports
                WHERE content IS NOT NULL AND stage IN ('Imported','Rejected','Failed')
                  AND updated_at < now() - $1 * interval '24 hours'
                ORDER BY updated_at LIMIT 100 FOR UPDATE SKIP LOCKED
            )
            """);
        cmd.Parameters.AddWithValue(days);
        return await cmd.ExecuteNonQueryAsync(ct);
    }
}
