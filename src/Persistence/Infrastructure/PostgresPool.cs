using Microsoft.Extensions.Options;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Owns the single application data source and releases it on host shutdown.</summary>
public sealed class PostgresPool : IPostgresPool, IAsyncDisposable
{
    /// <summary>Creates the pool from the validated connection settings.</summary>
    /// <param name="options">Host database settings.</param>
    public PostgresPool(IOptions<DatabaseOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _source = NpgsqlDataSource.Create(options.Value.ConnectionString);
    }

    /// <inheritdoc />
    public ValueTask<NpgsqlConnection> OpenConnectionAsync(CancellationToken ct) => _source.OpenConnectionAsync(ct);

    /// <inheritdoc />
    public NpgsqlCommand CreateCommand(string sql) => _source.CreateCommand(sql);

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _source.DisposeAsync();

    private readonly NpgsqlDataSource _source;
}
