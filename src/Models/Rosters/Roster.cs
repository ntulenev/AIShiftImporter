using System.Globalization;

namespace AIShiftImporter.Models;

/// <summary>A staff record from the local directory.</summary>
/// <param name="Id">Personnel number in partner files.</param>
/// <param name="Name">Display name.</param>
/// <param name="Team">Department for filtering the calendar.</param>
public sealed record Employee(string Id, string Name, string Team);

/// <summary>Untrusted shift values from the reader or operator.</summary>
/// <param name="EmployeeId">Personnel number.</param>
/// <param name="Date">Local start date.</param>
/// <param name="Start">Local start time.</param>
/// <param name="End">Local end time, possibly on the next day.</param>
public sealed record Draft(string EmployeeId, string Date, string Start, string End);

/// <summary>One local time interval linked to a directory entry.</summary>
/// <param name="EmployeeId">Verified personnel number.</param>
/// <param name="Start">Inclusive start.</param>
/// <param name="End">Exclusive end.</param>
/// <param name="ImportId">Originating job.</param>
public sealed record Shift(string EmployeeId, DateTime Start, DateTime End, Guid ImportId);

/// <summary>Normalizes overnight shifts and rejects the entire batch on any inconsistency.</summary>
public static class Roster
{
    /// <summary>Validates input before publishing a single shift.</summary>
    /// <param name="id">Originating job.</param>
    /// <param name="rows">Candidate rows.</param>
    /// <param name="employees">Current directory snapshot.</param>
    public static (List<Shift> Shifts, string? Issue) Check(Guid id, Draft[] rows, Employee[] employees)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(employees);
        if (rows.Length is 0 or > MAX_ROWS)
        {
            return ([], $"Provide between 1 and {MAX_ROWS} shifts.");
        }

        var known = employees.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        List<Shift> shifts = [];
        foreach (var row in rows)
        {
            var line = shifts.Count + 1;
            if (row is null || !known.Contains(row.EmployeeId))
            {
                return ([], $"Row {line}. Employee {row?.EmployeeId} is missing from the directory.");
            }

            if (!DateOnly.TryParseExact(row.Date, DATE_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None,
                    out var date) || date == DateOnly.MaxValue || date == DateOnly.MinValue
                || !ReadTime(row.Start, out var start) || !ReadTime(row.End, out var end) || start == end)
            {
                return ([], $"Row {line}. Check the date and start and end times.");
            }

            var finish = end < start ? date.AddDays(1) : date;
            shifts.Add(new(row.EmployeeId, date.ToDateTime(start), finish.ToDateTime(end), id));
        }

        Shift? previous = null;
        foreach (var shift in shifts.OrderBy(s => s.EmployeeId, StringComparer.Ordinal).ThenBy(s => s.Start))
        {
            if (shift.EmployeeId == previous?.EmployeeId && shift.Start < previous.End)
            {
                return ([], $"Overlapping shifts for {shift.EmployeeId} in this file.");
            }

            previous = shift;
        }

        return (shifts, null);
    }

    private static bool ReadTime(string text, out TimeOnly result) =>
        TimeOnly.TryParseExact(text, TIME_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);

    /// <summary>Maximum number of rows in a single submission.</summary>
    public const int MAX_ROWS = 5000;
    private const string DATE_FORMAT = "yyyy-MM-dd";
    private const string TIME_FORMAT = "HH:mm";
}
