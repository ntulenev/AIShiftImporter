using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Plans an atomic change against the locked import and its current directory snapshot.</summary>
public sealed class ImportTransition
{
    private ImportTransition(ImportDecision decision, Stage stage, string? issue = null,
        Roster? roster = null, int matches = 0)
    {
        _decision = decision;
        Stage = stage;
        Issue = issue;
        Schedule = roster;
        _matches = matches;
    }

    /// <summary>Checks the state transition and validates the whole proposal before publication.</summary>
    /// <param name="decision">Worker result or explicit operator action.</param>
    /// <param name="current">Locked import stage.</param>
    /// <param name="attempt">Most recent lease number.</param>
    /// <param name="staff">Directory entries matched to this proposal.</param>
    public static ImportTransition? Plan(ImportDecision decision, Stage current, int attempt,
        IReadOnlyCollection<Employee> staff)
    {
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(staff);
        if (!decision.CanApply(current, attempt))
        {
            return null;
        }

        if (decision.Proposal is not { } proposal)
        {
            return new(decision, Stage.Rejected);
        }

        if (proposal.Issue is { } issue)
        {
            return new(decision, proposal.Failed ? Stage.Failed : Stage.Pending, issue);
        }

        var roster = Roster.Create(decision.Id, proposal.Rows, staff, out var error);
        return roster is null
            ? new(decision, Stage.Pending, error, matches: staff.Count)
            : new(decision, Stage.Imported, roster: roster, matches: staff.Count);
    }

    /// <summary>Blocks a verified batch when the calendar already contains an overlapping assignment.</summary>
    /// <param name="employee">Employee with a conflicting interval.</param>
    public ImportTransition BlockOverlap(EmployeeNumber employee)
    {
        ArgumentNullException.ThrowIfNull(employee);
        if (Schedule is null || !Schedule.Shifts.Any(shift => shift.EmployeeId == employee))
        {
            throw new InvalidOperationException("The conflict must belong to this schedule.");
        }

        return new(_decision, Stage.Pending, $"{employee} already has a shift at this time.", matches: _matches);
    }

    /// <summary>Builds audit entries only for a change that can be committed.</summary>
    public ImmutableArray<Evidence> Audit()
    {
        if (IsConflict)
        {
            throw new InvalidOperationException("A rejected correction cannot change the import history.");
        }

        var trace = _decision.Trace;
        if (_decision.Proposal is { Issue: null })
        {
            int requested = _decision.RequestedEmployees.Length;
            trace = trace.Add(new("PostgreSQL directory", $"Matched {_matches} of {requested} employees."));
        }

        string outcome = Stage switch
        {
            Stage.Rejected => "The operator rejected the file.",
            Stage.Imported => Count == 1 ? "Published one shift." : $"Published {Count} shifts.",
            _ => Issue!
        };
        return trace.Add(new(Stage.ToString(), outcome));
    }

    /// <summary>Gets the resulting stage.</summary>
    public Stage Stage { get; }

    /// <summary>Gets the verified schedule, exclusively for successful publication.</summary>
    public Roster? Schedule { get; }

    /// <summary>Gets the number of shifts to commit.</summary>
    public int Count => Schedule?.Shifts.Length ?? 0;

    /// <summary>Gets the reason for manual review or failure.</summary>
    public string? Issue { get; }

    /// <summary>Gets whether an invalid correction must leave the pending record unchanged.</summary>
    public bool IsConflict => _decision.Attempt is null && Stage == Stage.Pending;

    /// <summary>Gets the new method, or null when rejection preserves the original one.</summary>
    public ImportMethod? Method => _decision.Proposal?.Method;

    /// <summary>Gets the new draft, or null when rejection preserves the original one.</summary>
    public ImmutableArray<Draft>? Rows => _decision.Proposal?.Rows;

    private readonly ImportDecision _decision;
    private readonly int _matches;
}
