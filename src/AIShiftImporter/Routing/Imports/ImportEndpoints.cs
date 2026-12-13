using System.Net.Mime;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Transport;

namespace AIShiftImporter.Routing;

/// <summary>Maps file submission, history, status and source downloads.</summary>
internal static class ImportEndpoints
{
    internal static void MapImports(this IEndpointRouteBuilder endpoints)
    {
        var imports = endpoints.MapGroup(PATH);
        imports.MapPost("/", UploadEndpoint.HandleAsync);
        imports.MapGet("/", async (bool? pending, int? offset, IImportQueries store, CancellationToken ct) =>
            (await store.ListAsync(pending ?? false, Math.Max(offset ?? 0, 0), ct)).Select(ImportResponse.From));
        imports.MapGet("/{id:guid}", async (Guid id, IImportQueries store, CancellationToken ct) =>
            await store.GetAsync(id, ct) is { } job ? Results.Ok(new ImportDetailsResponse(job))
                : Results.NotFound());
        imports.MapGet("/{id:guid}/source", async (Guid id, IImportQueries store, CancellationToken ct) =>
            await store.SourceAsync(id, ct) is { } file
                ? Results.File(file.OpenRead(), MediaTypeNames.Application.Octet, file.Name)
                : Results.NotFound());
        imports.MapReview();
    }

    internal const string PATH = "/api/imports";
}
