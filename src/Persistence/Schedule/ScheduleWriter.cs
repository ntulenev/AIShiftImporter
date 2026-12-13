using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Guards and inserts all shifts in the current publication transaction.</summary>
public sealed class ScheduleWriter : IScheduleWriter
{
    /// <inheritdoc />
    public async Task<ScheduleWriteResult> InsertAsync(NpgsqlConnection db, Roster roster, CancellationToken ct)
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
            ? ScheduleWriteResult.Overlap(new(employee)) : ScheduleWriteResult.Inserted;
    }
}
