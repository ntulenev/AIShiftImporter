using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Reserves one inference session per uploaded document.</summary>
/// <param name="pool">PostgreSQL connection pool.</param>
public sealed class ModelRunGuard(IPostgresPool pool) : IModelRunGuard
{
    /// <inheritdoc />
    public async Task<bool> TryStartAsync(IProcessingAttempt job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        await using var cmd = pool.CreateCommand("""
            UPDATE imports SET model_started=true
            WHERE id=$1 AND attempt=$2 AND stage='Processing' AND NOT model_started AND lease_until>now()
            """);
        cmd.Parameters.AddWithValue(job.Id);
        cmd.Parameters.AddWithValue(job.Attempt.Value);
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }
}
