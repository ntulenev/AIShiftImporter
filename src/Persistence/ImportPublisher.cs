using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Serializes publication and manual review in short transactions after inference.</summary>
public sealed class ImportPublisher : IImportPublisher
{
    /// <summary>Uses a single transaction for directory validation, conflict detection and publication.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    /// <param name="directory">Transactional directory access.</param>
    public ImportPublisher(IPostgresPool pool, IPublicationDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(directory);
        _pool = pool;
        _directory = directory;
    }

    /// <inheritdoc />
    public async Task<PublicationResult> FinishAsync(ImportDecision decision, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);
        await using var db = await _pool.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT stage, attempt FROM imports WHERE id=$1 FOR UPDATE";
        cmd.Parameters.AddWithValue(decision.Id);
        Stage stage;
        int attempt;
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct))
            {
                return PublicationResult.Conflict(CONFLICT);
            }

            stage = Enum.Parse<Stage>(reader.GetString(0));
            attempt = reader.GetInt32(1);
        }

        var ids = decision.RequestedEmployees;
        var staff = ids.IsEmpty ? [] : await _directory.LockMatchesAsync(db, ids, ct);
        var plan = ImportTransition.Plan(decision, stage, attempt == 0 ? null : new(attempt), staff);
        if (!plan.CanApply)
        {
            return PublicationResult.Conflict(plan.Issue);
        }

        var change = plan.Change;

        if (change.Schedule is { } roster && await PublishAsync(db, roster, ct) is { } employee)
        {
            change = change.BlockOverlap(employee);
        }

        if (change.IsConflict)
        {
            return PublicationResult.Conflict(change.Issue!);
        }

        cmd.CommandText = """
            UPDATE imports SET stage=$2, method=COALESCE($3,method), shift_count=$4, issue=$5,
                drafts=COALESCE($6::jsonb,drafts), trace=trace || $7::jsonb, updated_at=now(), lease_until=NULL
            WHERE id=$1
            """;
        cmd.Parameters.AddWithValue(change.Stage.ToString());
        cmd.Parameters.AddWithValue((object?)change.Method?.Code ?? DBNull.Value);
        cmd.Parameters.AddWithValue(change.Count);
        cmd.Parameters.AddWithValue((object?)change.Issue ?? DBNull.Value);
        cmd.Parameters.AddWithValue(change.Rows is { } rows ? JsonSerializer.Serialize(rows) : DBNull.Value);
        cmd.Parameters.AddWithValue(JsonSerializer.Serialize(change.Audit()));
        await cmd.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return PublicationResult.Committed;
    }

    private static async Task<EmployeeNumber?> PublishAsync(NpgsqlConnection db, Roster roster,
        CancellationToken ct)
    {
        // Serialize only the overlap check and insert, never agent calls.
        await using var command = db.CreateCommand();
        command.CommandText = "LOCK TABLE shifts IN SHARE ROW EXCLUSIVE MODE";
        await command.ExecuteNonQueryAsync(ct);
        command.CommandText = """
            WITH incoming AS (
                SELECT * FROM unnest($1::text[], $2::timestamp[], $3::timestamp[]) AS t(employee_id, starts, ends)
            ), conflict AS (
                SELECT i.employee_id FROM incoming i JOIN shifts s USING(employee_id)
                WHERE i.starts < s.ends AND i.ends > s.starts LIMIT 1
            ), saved AS (
                INSERT INTO shifts SELECT i.*, $4 FROM incoming i WHERE NOT EXISTS (SELECT FROM conflict)
            )
            SELECT employee_id FROM conflict
            """;
        var shifts = roster.Shifts;
        command.Parameters.AddWithValue(shifts.Select(s => s.EmployeeId.Value).ToArray());
        command.Parameters.AddWithValue(shifts.Select(s => s.Start).ToArray());
        command.Parameters.AddWithValue(shifts.Select(s => s.End).ToArray());
        command.Parameters.AddWithValue(roster.ImportId);
        return await command.ExecuteScalarAsync(ct) is string employee
            ? new EmployeeNumber(employee) : null;
    }

    private const string CONFLICT = "Import missing or already resolved.";
    private readonly IPostgresPool _pool;
    private readonly IPublicationDirectory _directory;
}
