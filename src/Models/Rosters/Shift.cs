using System.Globalization;

namespace AIShiftImporter.Models;

/// <summary>A scheduled interval in local wall time, shorter than one day.</summary>
public sealed record Shift
{
    /// <summary>Restores a shift from its normalized local timestamps.</summary>
    /// <param name="employeeId">Personnel number from the employee directory.</param>
    /// <param name="start">Inclusive local start.</param>
    /// <param name="end">Exclusive local end.</param>
    /// <param name="importId">Originating job.</param>
    public Shift(EmployeeNumber employeeId, DateTime start, DateTime end, Guid importId)
    {
        ArgumentNullException.ThrowIfNull(employeeId);
        if (start.Kind != DateTimeKind.Unspecified || end.Kind != DateTimeKind.Unspecified
            || end <= start || end - start >= TimeSpan.FromDays(1))
        {
            throw new ArgumentException("A shift must span less than one local day and end after it starts.");
        }

        EmployeeId = employeeId;
        Start = start;
        End = end;
        ImportId = importId;
    }

    internal static Shift? FromDraft(Guid id, EmployeeNumber employee, Draft row)
    {
        if (!DateOnly.TryParseExact(row.Date, DATE_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var date) || date == DateOnly.MaxValue || date == DateOnly.MinValue
            || !ReadTime(row.Start, out var start) || !ReadTime(row.End, out var end) || start == end)
        {
            return null;
        }

        var finish = end < start ? date.AddDays(1) : date;
        return new(employee, date.ToDateTime(start), finish.ToDateTime(end), id);
    }

    internal static Draft NormalizeLocalTimes(Draft row)
    {
        if (ReadTime(row.Start, out _) && ReadTime(row.End, out _))
        {
            return row;
        }

        if (!DateOnly.TryParseExact(row.Date, DATE_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var date) || !TryLocalTime(row.Start, out var start, out var startDate)
            || !TryLocalTime(row.End, out var end, out var endDate) || end == start
            || (startDate.HasValue && startDate != date)
            || (endDate.HasValue && endDate.Value.DayNumber - date.DayNumber != (end < start ? 1 : 0)))
        {
            return row;
        }

        return row with
        {
            Start = start.ToString(TIME_FORMAT, CultureInfo.InvariantCulture),
            End = end.ToString(TIME_FORMAT, CultureInfo.InvariantCulture)
        };
    }

    private static bool TryLocalTime(string value, out TimeOnly time, out DateOnly? date)
    {
        date = null;
        if (ReadTime(value, out time))
        {
            return true;
        }

        if (!DateTime.TryParseExact(value, _timestamps, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var local))
        {
            return false;
        }

        time = TimeOnly.FromDateTime(local);
        date = DateOnly.FromDateTime(local);
        return true;
    }

    /// <summary>Checks for shared working time. Adjacent shifts are allowed.</summary>
    /// <param name="other">Another assignment, possibly for a different employee.</param>
    public bool Overlaps(Shift other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return EmployeeId == other.EmployeeId && Start < other.End && other.Start < End;
    }

    private static bool ReadTime(string text, out TimeOnly result) =>
        TimeOnly.TryParseExact(text, TIME_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);

    /// <summary>Gets the assigned employee.</summary>
    public EmployeeNumber EmployeeId { get; }

    /// <summary>Gets the inclusive start.</summary>
    public DateTime Start { get; }

    /// <summary>Gets the exclusive end.</summary>
    public DateTime End { get; }

    /// <summary>Gets the originating job.</summary>
    public Guid ImportId { get; }

    private const string DATE_FORMAT = "yyyy-MM-dd";
    private const string TIME_FORMAT = "HH:mm";
    private static readonly string[] _timestamps = [DATE_FORMAT + " " + TIME_FORMAT, DATE_FORMAT + "'T'" + TIME_FORMAT];
}
