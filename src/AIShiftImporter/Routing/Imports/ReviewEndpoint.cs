using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using AIShiftImporter.Transport;

namespace AIShiftImporter.Routing;

/// <summary>Maps operator decisions on pending imports to HTTP responses.</summary>
internal static class ReviewEndpoint
{
    internal static void MapReview(this RouteGroupBuilder imports) =>
        imports.MapPost("/{id:guid}/review", ReviewAsync);

    private static async Task<IResult> ReviewAsync(Guid id, ReviewRequest decision, IImportPublisher store,
        CancellationToken ct)
    {
        ImportDecision action;
        if (decision.Reject)
        {
            action = ImportDecision.Reject(id);
        }
        else
        {
            var review = ImportDecision.Approve(id, decision.ToDrafts());
            if (!review.IsValid)
            {
                return Results.BadRequest(review.Issue);
            }

            action = review.Decision;
        }

        var publication = await store.FinishAsync(action, ct);
        return publication.Succeeded ? Results.NoContent() : Results.Conflict(publication.Issue);
    }
}
