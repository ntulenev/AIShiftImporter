using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Routing;

/// <summary>Queues a validated attachment and returns its polling location.</summary>
internal static class UploadEndpoint
{
    internal static async Task<IResult> HandleAsync(HttpRequest request, IUploadReader reader, IImportQueue queue,
        CancellationToken ct)
    {
        var result = await reader.ReadAsync(request, ct);
        if (result.File is not { } file)
        {
            return Results.BadRequest(result.Error);
        }

        var id = await queue.EnqueueAsync(file, ct);
        return Results.Accepted($"{ImportEndpoints.PATH}/{id}", new { id, status = Import.IN_PROGRESS });
    }
}
