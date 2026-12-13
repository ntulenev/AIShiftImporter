using System.Diagnostics.CodeAnalysis;

namespace AIShiftImporter.Models;

/// <summary>A complete operator decision or a reason to reject the request.</summary>
public sealed class ReviewDecisionResult
{
    internal ReviewDecisionResult(ImportDecision value) =>
        Decision = value ?? throw new ArgumentNullException(nameof(value));

    internal ReviewDecisionResult(string issue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issue);
        Issue = issue;
    }

    /// <summary>Gets whether the requested operation may proceed.</summary>
    [MemberNotNullWhen(true, nameof(Decision))]
    [MemberNotNullWhen(false, nameof(Issue))]
    public bool IsValid => Decision is not null;

    /// <summary>Gets the validated decision when the operation can proceed.</summary>
    public ImportDecision? Decision { get; }

    /// <summary>Gets the reason the operation was blocked.</summary>
    public string? Issue { get; }
}
