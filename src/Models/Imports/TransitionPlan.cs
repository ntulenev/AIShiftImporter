using System.Diagnostics.CodeAnalysis;

namespace AIShiftImporter.Models;

/// <summary>An applicable change or a conflict with the current state or lease.</summary>
public sealed class TransitionPlan
{
    internal TransitionPlan(ImportTransition value) =>
        Change = value ?? throw new ArgumentNullException(nameof(value));

    internal TransitionPlan(string issue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issue);
        Issue = issue;
    }

    /// <summary>Gets whether the requested operation may proceed.</summary>
    [MemberNotNullWhen(true, nameof(Change))]
    [MemberNotNullWhen(false, nameof(Issue))]
    public bool CanApply => Change is not null;

    /// <summary>Gets the validated change when the operation can proceed.</summary>
    public ImportTransition? Change { get; }

    /// <summary>Gets the reason the operation was blocked.</summary>
    public string? Issue { get; }
}
