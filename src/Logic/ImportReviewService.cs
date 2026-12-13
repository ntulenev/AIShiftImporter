using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Logic;

/// <summary>Applies an operator decision to a pending import.</summary>
public sealed class ImportReviewService : IImportReviewService
{
    /// <summary>Creates a review handler using the transactional publisher.</summary>
    /// <param name="publisher">Commits a validated decision.</param>
    public ImportReviewService(IImportPublisher publisher)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        _publisher = publisher;
    }

    /// <inheritdoc />
    public async Task<ReviewResult> ReviewAsync(ReviewCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ct.ThrowIfCancellationRequested();
        ImportDecision decision;
        if (command.Reject)
        {
            decision = ImportDecision.Reject(command.Id);
        }
        else
        {
            var approval = ImportDecision.Approve(command.Id, command.Rows);
            if (!approval.IsValid)
            {
                return ReviewResult.Invalid(approval.Issue);
            }

            decision = approval.Decision;
        }

        return ReviewResult.From(await _publisher.FinishAsync(decision, ct));
    }

    private readonly IImportPublisher _publisher;
}
