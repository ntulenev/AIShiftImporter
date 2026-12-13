using System.Diagnostics.CodeAnalysis;

namespace AIShiftImporter.Models;

/// <summary>Outcome of committing an import decision against the locked calendar.</summary>
public sealed class PublicationResult
{
    private PublicationResult(string? issue) => Issue = issue;

    /// <summary>Returns the conflict that prevented any changes.</summary>
    /// <param name="issue">Reason supplied to the operator or worker.</param>
    public static PublicationResult Conflict(string issue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issue);
        return new(issue);
    }

    /// <summary>Gets the successful transaction result.</summary>
    public static PublicationResult Committed { get; } = new(null);

    /// <summary>Gets whether the decision was committed.</summary>
    [MemberNotNullWhen(false, nameof(Issue))]
    public bool Succeeded => Issue is null;

    /// <summary>Gets the conflict reason for an uncommitted decision.</summary>
    public string? Issue { get; }
}
