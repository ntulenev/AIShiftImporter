using System.Net.Mime;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Routing;

/// <summary>Maps file submission, history, status and source downloads.</summary>
internal static class ImportEndpoints
{
    internal static void MapImports(this IEndpointRouteBuilder endpoints)
    {
        var imports = endpoints.MapGroup(IMPORTS);
        imports.MapPost("/", UploadAsync);
        imports.MapGet("/", (bool? pending, int? offset, IImportQueries store, CancellationToken ct) =>
            store.ListAsync(pending ?? false, Math.Max(offset ?? 0, 0), ct));
        imports.MapGet("/{id:guid}", async (Guid id, IImportQueries store, CancellationToken ct) =>
            await store.GetAsync(id, ct) is { } job ? Results.Ok(job) : Results.NotFound());
        imports.MapGet("/{id:guid}/source", async (Guid id, IImportQueries store, CancellationToken ct) =>
            await store.SourceAsync(id, ct) is { } file
                ? Results.File(file.OpenRead(), MediaTypeNames.Application.Octet, file.Name)
                : Results.NotFound());
        imports.MapReview();
    }

    private static async Task<IResult> UploadAsync(HttpRequest request, IUploadReader reader, IImportQueue queue,
        CancellationToken ct)
    {
        var result = await reader.ReadAsync(request, ct);
        if (result.File is not { } file)
        {
            return Results.BadRequest(result.Error);
        }

        var id = await queue.EnqueueAsync(file, ct);
        return Results.Accepted($"{IMPORTS}/{id}", new { id, status = Import.IN_PROGRESS });
    }

    private const string IMPORTS = "/api/imports";
}
