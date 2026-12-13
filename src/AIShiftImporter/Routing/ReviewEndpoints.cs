using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Routing;

/// <summary>Maps operator decisions on pending imports to HTTP responses.</summary>
internal static class ReviewEndpoints
{
    internal static void MapReview(this RouteGroupBuilder imports) =>
        imports.MapPost("/{id:guid}/review", ReviewAsync);

    private static async Task<IResult> ReviewAsync(Guid id, Decision decision, IImportPublisher store,
        CancellationToken ct)
    {
        string? error = null;
        var action = decision.Reject ? ImportDecision.Reject(id) : ImportDecision.Approve(id, decision.Rows, out error);
        if (action is null)
        {
            return Results.BadRequest(error);
        }

        var issue = await store.FinishAsync(action, ct);
        return issue is null ? Results.NoContent() : Results.Conflict(issue);
    }
}
