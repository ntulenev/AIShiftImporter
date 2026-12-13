using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Validates an operator decision and commits it against the current calendar.</summary>
public interface IImportReviewService
{
    /// <summary>Attempts to resolve a pending import.</summary>
    /// <param name="command">Operator intent and replacement shifts.</param>
    /// <param name="ct">Request cancellation signal.</param>
    Task<ReviewResult> ReviewAsync(ReviewCommand command, CancellationToken ct);
}
