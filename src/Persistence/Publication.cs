using System.Text.Json;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Serializes publication and manual review in short transactions after inference.</summary>
public sealed partial class ImportStore
{
    /// <summary>Commits a worker result or a manual resolution if its precondition still holds.</summary>
    /// <param name="id">Original job.</param>
    /// <param name="attempt">Lease number, or null for a manual decision.</param>
    /// <param name="proposal">Candidate data, or null to reject a pending job.</param>
    /// <param name="trace">Evidence for this decision.</param>
    /// <param name="ct">Cancellation signal.</param>
    public async Task<string?> FinishAsync(Guid id, int? attempt, Proposal? proposal, List<Evidence> trace,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(trace);
        await using var db = await _pool.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id FROM imports WHERE id=$1 AND
              (($2::int IS NULL AND stage='Pending') OR (stage='Processing' AND attempt=$2)) FOR UPDATE
            """;
        cmd.Parameters.AddWithValue(id);
        cmd.Parameters.AddWithValue((object?)attempt ?? DBNull.Value);
        if (await cmd.ExecuteScalarAsync(ct) is null)
        {
            return "Import missing or already resolved.";
        }

        var rows = proposal?.Rows ?? [];
        string? issue = proposal?.Issue;
        if (proposal is { Failed: false } && issue is null)
        {
            var ids = rows.Select(r => r?.EmployeeId).Where(EmployeeNumber.IsValid)
                .Select(number => new EmployeeNumber(number!)).Distinct().ToArray();
            var staff = await ReadEmployeesAsync(db, ids, ct);
            trace.Add(new("PostgreSQL directory", $"Matched {staff.Length} of {ids.Length} employees."));
            if (Roster.Create(id, rows, staff, out issue) is { } roster)
            {
                issue = await PublishAsync(db, roster, ct);
            }
            if (issue is not null && attempt is null)
            {
                return issue;
            }
        }

        var stage = proposal is null ? Stage.Rejected : proposal.Failed ? Stage.Failed
            : issue is null ? Stage.Imported : Stage.Pending;
        int count = stage == Stage.Imported ? rows.Length : 0;
        var outcome = stage switch
        {
            Stage.Rejected => "The operator rejected the file.",
            Stage.Imported => count == 1 ? "Published one shift." : $"Published {count} shifts.",
            _ => issue ?? "Processing failed."
        };
        trace.Add(new(stage.ToString(), outcome));
        cmd.Parameters.Clear();
        cmd.CommandText = """
            UPDATE imports SET stage=$2, method=COALESCE($3,method), shift_count=$4, issue=$5,
                drafts=COALESCE($6::jsonb,drafts), trace=trace || $7::jsonb, updated_at=now(), lease_until=NULL
            WHERE id=$1
            """;
        cmd.Parameters.AddWithValue(id);
        cmd.Parameters.AddWithValue(stage.ToString());
        cmd.Parameters.AddWithValue((object?)proposal?.Method ?? DBNull.Value);
        cmd.Parameters.AddWithValue(count);
        cmd.Parameters.AddWithValue((object?)issue ?? DBNull.Value);
        cmd.Parameters.AddWithValue(proposal is null ? DBNull.Value : JsonSerializer.Serialize(rows));
        cmd.Parameters.AddWithValue(JsonSerializer.Serialize(trace));
        await cmd.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return null;
    }

    private static async Task<string?> PublishAsync(NpgsqlConnection db, Roster roster, CancellationToken ct)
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
            ? $"{employee} already has a shift at this time." : null;
    }
}
