using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Stores one usage event per step.</summary>
public sealed class TokenLedger : ITokenLedger
{
    /// <summary>Uses the shared application pool.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    public TokenLedger(IPostgresPool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task RecordAsync(TokenUsage usage, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(usage);
        for (int attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await InsertAsync(usage, ct);
                return;
            }
            catch (Exception error) when (attempt < MAX_WRITES && IsTransient(error))
            {
                await Task.Delay(_retryDelay * attempt, ct);
            }
        }
    }

    private static bool IsTransient(Exception error) =>
        error is NpgsqlException { IsTransient: true } or TimeoutException;

    private async Task InsertAsync(TokenUsage usage, CancellationToken ct)
    {
        const string INSERT = """
            INSERT INTO token_usage (import_id, attempt, turn, model, input_tokens, output_tokens, total_tokens)
            VALUES ($1,$2,$3,$4,$5,$6,$7) ON CONFLICT (import_id, attempt, turn) DO NOTHING
            """;
        await using var cmd = _pool.CreateCommand(INSERT);
        cmd.Parameters.AddWithValue(usage.ImportId);
        cmd.Parameters.AddWithValue(usage.Attempt.Value);
        cmd.Parameters.AddWithValue(usage.Turn.Value);
        cmd.Parameters.AddWithValue(usage.Model);
        cmd.Parameters.AddWithValue((object?)usage.Tokens.Input ?? DBNull.Value);
        cmd.Parameters.AddWithValue((object?)usage.Tokens.Output ?? DBNull.Value);
        cmd.Parameters.AddWithValue((object?)usage.Tokens.Total ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private const int MAX_WRITES = 3;
    private static readonly TimeSpan _retryDelay = TimeSpan.FromMilliseconds(100);
    private readonly IPostgresPool _pool;
}
