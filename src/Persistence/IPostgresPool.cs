using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Opens connections and creates standalone commands on the shared PostgreSQL pool.</summary>
public interface IPostgresPool
{
    /// <summary>Rents a connection for a multi-step operation.</summary>
    /// <param name="ct">Cancellation signal.</param>
    ValueTask<NpgsqlConnection> OpenConnectionAsync(CancellationToken ct);

    /// <summary>Creates a command that acquires its own connection on execution.</summary>
    /// <param name="sql">Parameterized SQL statement.</param>
    NpgsqlCommand CreateCommand(string sql);
}
