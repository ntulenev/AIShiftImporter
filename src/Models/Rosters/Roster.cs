using System.Collections.Immutable;

namespace AIShiftImporter.Models;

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
    public static RosterValidationResult Create(Guid id, IReadOnlyList<Draft> rows,
        IEnumerable<Employee> employees)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(employees);
        if (rows.Count is 0 or > MAX_ROWS)
        {
            return new($"Provide between 1 and {MAX_ROWS} shifts.");
        }

        var known = employees.Select(e => e.Id).ToDictionary(number => number.Value, StringComparer.Ordinal);
        var shifts = ImmutableArray.CreateBuilder<Shift>(rows.Count);
        foreach (var row in rows)
        {
            int line = shifts.Count + 1;
            if (row?.EmployeeId is not { } number || !known.TryGetValue(number, out var employee))
            {
                return new($"Row {line}. Employee {row?.EmployeeId} is missing from the directory.");
            }

            if (Shift.FromDraft(id, employee, row) is not { } shift)
            {
                return new($"Row {line}. Check the date and start and end times.");
            }

            shifts.Add(shift);
        }

        Shift? previous = null;
        foreach (var shift in shifts.OrderBy(s => s.EmployeeId.Value, StringComparer.Ordinal).ThenBy(s => s.Start))
        {
            if (previous is not null && previous.Overlaps(shift))
            {
                return new($"Overlapping shifts for {shift.EmployeeId} in this file.");
            }

            previous = shift;
        }

        return new(new Roster(shifts.MoveToImmutable()));
    }

    /// <summary>Gets the verified assignments in their original order.</summary>
    public ImmutableArray<Shift> Shifts { get; }

    /// <summary>Gets the single import shared by every assignment.</summary>
    public Guid ImportId => Shifts[0].ImportId;

    /// <summary>Maximum number of rows in a single submission.</summary>
    public const int MAX_ROWS = 5000;
}
