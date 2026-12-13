using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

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
        const string INSERT = """
            INSERT INTO token_usage (import_id, attempt, turn, model, input_tokens, output_tokens, total_tokens)
            VALUES ($1,$2,$3,$4,$5,$6,$7) ON CONFLICT DO NOTHING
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

    private readonly IPostgresPool _pool;
}
