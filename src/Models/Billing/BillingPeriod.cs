namespace AIShiftImporter.Models;

/// <summary>Inclusive UTC dates for a bounded daily usage query.</summary>
public sealed record BillingPeriod
{
    private BillingPeriod(DateOnly from, DateOnly to)
    {
        From = from;
        To = to;
    }

    /// <summary>Creates a finite reporting period, or returns null for an invalid range.</summary>
    /// <param name="from">First day to include.</param>
    /// <param name="to">Last day to include.</param>
    public static BillingPeriod? Create(DateOnly from, DateOnly to)
    {
        // Npgsql maps the two DateOnly extremes to PostgreSQL infinity.
        if (from == DateOnly.MinValue || to == DateOnly.MaxValue || from > to
            || to.DayNumber - from.DayNumber >= MAX_DAYS)
        {
            return null;
        }

        return new(from, to);
    }

    /// <summary>Gets the first UTC day.</summary>
    public DateOnly From { get; }

    /// <summary>Gets the last UTC day.</summary>
    public DateOnly To { get; }

    /// <summary>Maximum number of days in one report, including both endpoints.</summary>
    public const int MAX_DAYS = 366;
}
