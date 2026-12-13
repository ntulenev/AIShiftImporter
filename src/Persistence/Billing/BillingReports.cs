using System.Collections.Immutable;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Aggregates daily usage in UTC regardless of session timezone.</summary>
public sealed class BillingReports : IBillingReports
{
    /// <summary>Uses the shared application pool.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    public BillingReports(IPostgresPool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task<ImmutableArray<DailyUsage>> ReadAsync(BillingPeriod period, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(period);
        const string QUERY = """
            WITH reports AS (
                SELECT import_id, recorded_at, input_tokens, output_tokens,
                       coalesce(total_tokens, input_tokens::bigint + output_tokens) AS total
                FROM token_usage
                WHERE recorded_at >= ($1::date::timestamp AT TIME ZONE 'UTC')
                  AND recorded_at < (($2::date + 1)::timestamp AT TIME ZONE 'UTC')
            ), classified AS (
                SELECT *, coalesce(input_tokens,0)::bigint + coalesce(output_tokens,0) <= total AS consistent
                FROM reports
            ), daily AS (
                SELECT (recorded_at AT TIME ZONE 'UTC')::date AS day,
                       count(DISTINCT import_id) AS imports, count(*) AS calls,
                       sum(input_tokens) FILTER (WHERE consistent) AS inputs,
                       sum(output_tokens) FILTER (WHERE consistent) AS outputs,
                       sum(total)::bigint AS total,
                       count(*) FILTER (WHERE total IS NULL) AS missing
                FROM classified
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

        return [.. days];
    }

    private const int CALLS = 2;
    private const int INPUT = 3;
    private const int OUTPUT = 4;
    private const int TOTAL = 5;
    private const int MISSING = 6;
    private readonly IPostgresPool _pool;
}
