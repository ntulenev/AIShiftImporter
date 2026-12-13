namespace AIShiftImporter.Models;

/// <summary>Result of applying a manual review.</summary>
public sealed class ReviewResult
{
    private ReviewResult(ReviewOutcome outcome, string? issue)
    {
        Outcome = outcome;
        Issue = issue;
    }

    /// <summary>Describes a rejected command before publication.</summary>
    /// <param name="issue">Validation failure.</param>
    public static ReviewResult Invalid(string issue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issue);
        return new(ReviewOutcome.Invalid, issue);
    }

    /// <summary>Converts a publication result to a review outcome.</summary>
    /// <param name="result">Result of the attempted commit.</param>
    public static ReviewResult From(PublicationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new(result.Succeeded ? ReviewOutcome.Committed : ReviewOutcome.Conflict, result.Issue);
    }

    /// <summary>Gets the operator-visible outcome.</summary>
    public ReviewOutcome Outcome { get; }

    /// <summary>Gets the reason when the decision could not be applied.</summary>
    public string? Issue { get; }
}
