using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>A staff record from the local directory.</summary>
/// <param name="Id">Personnel number in partner files.</param>
/// <param name="Name">Display name.</param>
/// <param name="Team">Department for filtering the calendar.</param>
public sealed record Employee(EmployeeNumber Id, string Name, string Team);

/// <summary>Raw shift values retained for review, including incomplete or invalid data.</summary>
/// <param name="EmployeeId">Personnel number.</param>
/// <param name="Date">Local start date.</param>
/// <param name="Start">Local start time.</param>
/// <param name="End">Local end time, possibly on the next day.</param>
public sealed record Draft(string EmployeeId, string Date, string Start, string End);

/// <summary>A complete batch of verified shifts for a single import.</summary>
public sealed class Roster
{
    private Roster(ImmutableArray<Shift> shifts)
    {
        Shifts = shifts;
    }

    /// <summary>Verifies the entire batch before exposing any shifts to the publisher.</summary>
    /// <param name="id">Originating job.</param>
    /// <param name="rows">Candidate rows in source order.</param>
    /// <param name="employees">Current directory snapshot.</param>
    /// <param name="issue">Reason for blocking the entire batch, if any.</param>
    public static Roster? Create(Guid id, IReadOnlyList<Draft> rows, IEnumerable<Employee> employees,
        out string? issue)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(employees);
        if (rows.Count is 0 or > MAX_ROWS)
        {
            issue = $"Provide between 1 and {MAX_ROWS} shifts.";
            return null;
        }

        var known = employees.Select(e => e.Id).ToDictionary(number => number.Value, StringComparer.Ordinal);
        var shifts = ImmutableArray.CreateBuilder<Shift>(rows.Count);
        foreach (var row in rows)
        {
            int line = shifts.Count + 1;
            if (row?.EmployeeId is not { } number || !known.TryGetValue(number, out var employee))
            {
                issue = $"Row {line}. Employee {row?.EmployeeId} is missing from the directory.";
                return null;
            }

            if (Shift.FromDraft(id, employee, row) is not { } shift)
            {
                issue = $"Row {line}. Check the date and start and end times.";
                return null;
            }

            shifts.Add(shift);
        }

        Shift? previous = null;
        foreach (var shift in shifts.OrderBy(s => s.EmployeeId.Value, StringComparer.Ordinal).ThenBy(s => s.Start))
        {
            if (previous is not null && previous.Overlaps(shift))
            {
                issue = $"Overlapping shifts for {shift.EmployeeId} in this file.";
                return null;
            }

            previous = shift;
        }

        issue = null;
        return new(shifts.MoveToImmutable());
    }

    /// <summary>Gets the verified assignments in their original order.</summary>
    public ImmutableArray<Shift> Shifts { get; }

    /// <summary>Gets the single import shared by every assignment.</summary>
    public Guid ImportId => Shifts[0].ImportId;

    /// <summary>Maximum number of rows in a single submission.</summary>
    public const int MAX_ROWS = 5000;
}
