namespace AIShiftImporter.Persistence;

/// <summary>Applies embedded schema migrations before workers and HTTP requests start.</summary>
public sealed class DatabaseInitializer : IDatabaseInitializer
{
    /// <summary>Uses the shared application pool.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    public DatabaseInitializer(IPostgresPool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task InitializeAsync(CancellationToken ct)
    {
        await using var db = await _pool.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var command = db.CreateCommand();
        command.CommandText = """
            SELECT pg_advisory_xact_lock(5176001);
            CREATE TABLE IF NOT EXISTS migrations (name text PRIMARY KEY);
            """;
        await command.ExecuteNonQueryAsync(ct);
        var assembly = typeof(DatabaseInitializer).Assembly;
        foreach (var script in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".sql")).Order())
        {
            command.CommandText = "INSERT INTO migrations VALUES ($1) ON CONFLICT DO NOTHING";
            command.Parameters.AddWithValue(script);
            int added = await command.ExecuteNonQueryAsync(ct);
            command.Parameters.Clear();
            if (added == 1)
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(script)!);
                command.CommandText = await reader.ReadToEndAsync(ct);
                await command.ExecuteNonQueryAsync(ct);
            }
        }

        await tx.CommitAsync(ct);
    }

    private readonly IPostgresPool _pool;
}
