using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Stores one usage event per step and aggregates in UTC regardless of session timezone.</summary>
public sealed class TokenLedger : ITokenLedger
{
    /// <summary>Uses the shared application pool.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    public TokenLedger(NpgsqlDataSource pool)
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
        cmd.Parameters.AddWithValue(usage.Attempt);
        cmd.Parameters.AddWithValue(usage.Turn);
        cmd.Parameters.AddWithValue(usage.Model);
        cmd.Parameters.AddWithValue((object?)usage.Input ?? DBNull.Value);
        cmd.Parameters.AddWithValue((object?)usage.Output ?? DBNull.Value);
        cmd.Parameters.AddWithValue((object?)usage.Total ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Validates an inclusive range before reading daily totals.</summary>
    /// <param name="from">First UTC date.</param>
    /// <param name="to">Last UTC date.</param>
    /// <param name="ct">Request cancellation.</param>
    public Task<List<DailyUsage>> ReadAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        ReadAsync(BillingPeriod.Create(from, to) ?? throw new ArgumentOutOfRangeException(nameof(to),
            $"Select a period of 1 to {BillingPeriod.MAX_DAYS} days."), ct);

    /// <summary>Returns daily totals, including days without requests.</summary>
    /// <param name="period">Validated UTC reporting period.</param>
    /// <param name="ct">Request cancellation.</param>
    public async Task<List<DailyUsage>> ReadAsync(BillingPeriod period, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(period);
        const string QUERY = """
            WITH daily AS (
                SELECT (recorded_at AT TIME ZONE 'UTC')::date AS day,
                       count(DISTINCT import_id) AS imports, count(*) AS calls,
                       sum(input_tokens) AS inputs, sum(output_tokens) AS outputs, sum(total_tokens) AS total,
                       count(*) FILTER (WHERE total_tokens IS NULL) AS missing
                FROM token_usage
                WHERE recorded_at >= ($1::date::timestamp AT TIME ZONE 'UTC')
                  AND recorded_at < (($2::date + 1)::timestamp AT TIME ZONE 'UTC')
                GROUP BY 1
            )
            SELECT day, coalesce(imports,0), coalesce(calls,0), coalesce(inputs,0), coalesce(outputs,0),
                   coalesce(total,0), coalesce(missing,0)
            FROM (SELECT $1::date + n AS day FROM generate_series(0,$2::date-$1::date) n) days
            LEFT JOIN daily USING (day) ORDER BY day
            """;
        await using var cmd = _pool.CreateCommand(QUERY);
        cmd.Parameters.AddWithValue(period.From);
        cmd.Parameters.AddWithValue(period.To);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        List<DailyUsage> days = [];
        while (await reader.ReadAsync(ct))
        {
            days.Add(new(reader.GetFieldValue<DateOnly>(0), reader.GetInt64(1), reader.GetInt64(CALLS),
                reader.GetInt64(INPUT), reader.GetInt64(OUTPUT), reader.GetInt64(TOTAL), reader.GetInt64(MISSING)));
        }

        return days;
    }

    private const int CALLS = 2;
    private const int INPUT = 3;
    private const int OUTPUT = 4;
    private const int TOTAL = 5;
    private const int MISSING = 6;
    private readonly NpgsqlDataSource _pool;
}
