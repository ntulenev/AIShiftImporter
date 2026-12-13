using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using AIShiftImporter.Transport;

namespace AIShiftImporter.Routing;

/// <summary>Queues a validated attachment and returns its polling location.</summary>
internal static class UploadEndpoint
{
    internal static async Task<IResult> HandleAsync(HttpRequest request, IUploadReader reader, IImportInbox queue,
        CancellationToken ct)
    {
        var result = await reader.ReadAsync(request, ct);
        if (result.File is not { } file)
        {
            return Results.BadRequest(result.Error);
        }

        IdempotencyKey? key = null;
        if (request.Headers.TryGetValue(KEY_HEADER, out var values))
        {
            if (values.Count != 1 || !IdempotencyKey.IsValid(values[0]))
            {
                return Results.BadRequest("Supply one Idempotency-Key with 1 to 128 URL-safe characters.");
            }

            key = new(values[0]!);
        }

        var receipt = await queue.EnqueueAsync(file, key, ct);
        if (receipt.Id is not { } id)
        {
            return Results.Conflict("Idempotency-Key already used for a different file.");
        }

        return Results.Accepted($"{ImportEndpoints.PATH}/{id}", new ImportAcceptedResponse(id));
    }

    private const string KEY_HEADER = "Idempotency-Key";
}
