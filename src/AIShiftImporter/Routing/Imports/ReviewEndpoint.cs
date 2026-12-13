using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using AIShiftImporter.Transport;

namespace AIShiftImporter.Routing;

/// <summary>Maps operator decisions on pending imports to HTTP responses.</summary>
internal static class ReviewEndpoint
{
    internal static void MapReview(this RouteGroupBuilder imports) =>
        imports.MapPost("/{id:guid}/review", ReviewAsync);

    private static async Task<IResult> ReviewAsync(Guid id, ReviewRequest request, IImportReviewService service,
        CancellationToken ct)
    {
        var result = await service.ReviewAsync(request.ToCommand(id), ct);
        return result.Outcome switch
        {
            ReviewOutcome.Invalid => Results.BadRequest(result.Issue),
            ReviewOutcome.Conflict => Results.Conflict(result.Issue),
            ReviewOutcome.Committed => Results.NoContent(),
            _ => throw new InvalidOperationException("Unknown review outcome.")
        };
    }
}
