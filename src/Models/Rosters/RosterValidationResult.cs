using System.Diagnostics.CodeAnalysis;

namespace AIShiftImporter.Models;

/// <summary>Batch validation returns all shifts or one blocking issue.</summary>
public sealed class RosterValidationResult
{
    internal RosterValidationResult(Roster value) =>
        Schedule = value ?? throw new ArgumentNullException(nameof(value));

    internal RosterValidationResult(string issue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issue);
        Issue = issue;
    }

    /// <summary>Gets whether the requested operation may proceed.</summary>
    [MemberNotNullWhen(true, nameof(Schedule))]
    [MemberNotNullWhen(false, nameof(Issue))]
    public bool IsValid => Schedule is not null;

    /// <summary>Gets the validated schedule when the operation can proceed.</summary>
    public Roster? Schedule { get; }

    /// <summary>Gets the reason the operation was blocked.</summary>
    public string? Issue { get; }
}
