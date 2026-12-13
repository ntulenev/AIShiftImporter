using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Directory evidence collected during one attempt to interpret a partner schedule.</summary>
public sealed class RosterEvidence
{
    /// <summary>Records only requested matches and remembers every unresolved number across tool calls.</summary>
    /// <param name="requested">Distinct numbers submitted for verification.</param>
    /// <param name="matches">Directory entries returned by the lookup.</param>
    public ImmutableArray<EmployeeNumber> RecordLookup(IEnumerable<EmployeeNumber> requested,
        IEnumerable<Employee> matches)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(matches);
        var found = matches.Select(employee => employee.Id).ToHashSet();
        var numbers = requested.ToHashSet();
        _confirmed.UnionWith(numbers.Intersect(found));
        var unknown = numbers.Except(found).ToImmutableArray();
        _missing.UnionWith(unknown);
        return unknown;
    }

    /// <summary>Checks directory matches and independently countable source assignments.</summary>
    /// <param name="command">Proposed shifts and supporting evidence.</param>
    /// <param name="source">Immutable content inspected by the agent.</param>
    public Proposal Verify(SubmitRoster command, RosterDocument source)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(source);
        var proposal = Submit(command.Rows, source.PersonnelNumbers(), source.Complete, command.Evidence, command.Issue);
        if (proposal.Outcome != ProposalOutcome.Candidate)
        {
            return proposal;
        }

        if (!source.Supports(command))
        {
            return Proposal.ForReview(ImportMethod.Agent, command.Rows, "Confirm the source for each proposed shift.");
        }

        return !source.CoversSchedule(command.Rows)
            ? Proposal.ForReview(ImportMethod.Agent, command.Rows, "Check missing or inconsistent shifts.")
            : proposal;
    }

    /// <summary>Checks an agent submission against the source and all lookups from the same attempt.</summary>
    /// <param name="rows">Assignments proposed by the agent.</param>
    /// <param name="source">Numbers detected independently in text, or null for an image.</param>
    /// <param name="complete">Whether every worksheet was read.</param>
    /// <param name="evidence">Source references supplied by the agent.</param>
    /// <param name="issue">Remaining ambiguity reported by the model.</param>
    public Proposal Submit(IReadOnlyList<Draft> rows, IReadOnlySet<EmployeeNumber>? source, bool complete,
        string? evidence, string? issue)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var captured = rows.ToImmutableArray();
        if (_missing.Count > 0)
        {
            issue = $"Unknown ID(s) {string.Join(", ", _missing)}. Check the employee number.";
        }
        else if (string.IsNullOrWhiteSpace(issue))
        {
            issue = !complete || string.IsNullOrWhiteSpace(evidence)
                ? "Missing sheets or evidence."
                : VerifyEmployees(captured, source);
        }

        return string.IsNullOrWhiteSpace(issue)
            ? Proposal.Candidate(ImportMethod.Agent, captured)
            : Proposal.ForReview(ImportMethod.Agent, captured, issue);
    }

    private string? VerifyEmployees(IReadOnlyList<Draft> rows, IReadOnlySet<EmployeeNumber>? source)
    {
        HashSet<EmployeeNumber> proposed = [];
        foreach (var row in rows)
        {
            if (!EmployeeNumber.IsValid(row?.EmployeeId))
            {
                return "Check the employee number on every shift.";
            }

            proposed.Add(new(row.EmployeeId));
        }

        return proposed.Count > 0 && _confirmed.SetEquals(proposed) && (source is null || source.SetEquals(proposed))
            ? null : "Employee IDs differ across the file, lookup and proposal.";
    }

    private readonly HashSet<EmployeeNumber> _confirmed = [];
    private readonly HashSet<EmployeeNumber> _missing = [];
}
