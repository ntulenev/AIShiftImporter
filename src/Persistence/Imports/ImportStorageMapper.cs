using System.Collections.Immutable;
using System.Text.Json;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Maps stored import columns and JSON snapshots independently of the HTTP contract.</summary>
internal static class ImportStorageMapper
{
    internal static Import ReadImport(NpgsqlDataReader reader, bool full) =>
        new((Guid)reader["id"], (string)reader["name"], (DateTime)reader["created_at"],
            (DateTime)reader["updated_at"], Enum.Parse<Stage>((string)reader["stage"]),
            ImportMethod.FromStorage((string)reader["method"]),
            (int)reader["shift_count"], reader["issue"] as string,
            full ? JsonSerializer.Deserialize<ImmutableArray<Draft>>((string)reader["drafts"]) : [],
            full ? JsonSerializer.Deserialize<ImmutableArray<Evidence>>((string)reader["trace"]) : [],
            full && (bool)reader["expired"]);

    internal static Job ReadClaim(NpgsqlDataReader reader) =>
        new((Guid)reader["id"], new((int)reader["attempt"]), ReadSource(reader));

    internal static Upload ReadSource(NpgsqlDataReader reader) =>
        new((string)reader["name"], (byte[])reader["content"]);

    internal static LockedImport ReadLock(NpgsqlDataReader reader)
    {
        int attempt = (int)reader["attempt"];
        return new(Enum.Parse<Stage>((string)reader["stage"]), attempt == 0 ? null : new(attempt));
    }

    internal static void BindChange(NpgsqlCommand cmd, ImportTransition change)
    {
        cmd.Parameters.AddWithValue(change.Stage.ToString());
        cmd.Parameters.AddWithValue((object?)change.Method?.Code ?? DBNull.Value);
        cmd.Parameters.AddWithValue(change.Count);
        cmd.Parameters.AddWithValue((object?)change.Issue ?? DBNull.Value);
        cmd.Parameters.AddWithValue(change.Rows is { } rows ? JsonSerializer.Serialize(rows) : DBNull.Value);
        cmd.Parameters.AddWithValue(JsonSerializer.Serialize(ImportHistoryFormatter.Format(change)));
    }
}
