using System.Net.Mime;
using AIShiftImporter.Agent;
using AIShiftImporter.Models;
using AIShiftImporter.Persistence;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Routing;

/// <summary>HTTP boundary for submission, polling and the operator workspace.</summary>
internal static class Endpoints
{
    internal static void MapImports(this WebApplication app)
    {
        app.MapGet("/api/settings", (IOptions<AgentOptions> options) => new
        {
            aiEnabled = options.Value.IsAvailable
        });
        app.MapGet("/api/billing", BillingAsync);
        var imports = app.MapGroup(IMPORTS);
        imports.MapPost("/", UploadAsync);
        imports.MapGet("/", (bool? pending, int? offset, ImportStore store, CancellationToken ct) =>
            store.ListAsync(pending ?? false, Math.Max(offset ?? 0, 0), ct));
        imports.MapGet("/{id:guid}", async (Guid id, ImportStore store, CancellationToken ct) =>
            await store.GetAsync(id, ct) is { } job ? Results.Ok(job) : Results.NotFound());
        imports.MapGet("/{id:guid}/source", async (Guid id, ImportStore store, CancellationToken ct) =>
            await store.SourceAsync(id, ct) is { } file
                ? Results.File(file.Content, MediaTypeNames.Application.Octet, file.Name)
                : Results.NotFound());
        imports.MapPost("/{id:guid}/review", ReviewAsync);
        app.MapGet("/api/schedule", async (DateOnly from, ImportStore store, CancellationToken ct) =>
        {
            var (employees, shifts, pending) = await store.WeekAsync(from, ct);
            return Results.Ok(new
            {
                employees = employees.Select(e => new { id = e.Id.Value, e.Name, e.Team }),
                shifts = shifts.Select(s => new { employeeId = s.EmployeeId.Value, s.Start, s.End, s.ImportId }),
                pending
            });
        });
    }

    private static async Task<IResult> BillingAsync(DateOnly from, DateOnly to, TokenLedger ledger,
        CancellationToken ct)
    {
        if (BillingPeriod.Create(from, to) is not { } period)
        {
            return Results.BadRequest($"Select a period of 1 to {BillingPeriod.MAX_DAYS} days.");
        }

        return Results.Ok(await ledger.ReadAsync(period, ct));
    }

    private static async Task<IResult> UploadAsync(HttpRequest request, ImportStore store, CancellationToken ct)
    {
        if (!request.HasFormContentType || request.Headers["Sec-Fetch-Site"] == "cross-site")
        {
            return Results.BadRequest("Send multipart/form-data with a file field.");
        }

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(ct);
        }
        catch (InvalidDataException)
        {
            return Results.BadRequest("Invalid multipart form.");
        }

        var file = form.Files.GetFile("file");
        if (file is null || form.Files.Count != 1 || file.Length is 0 or > MAX_BYTES)
        {
            return Results.BadRequest("Select one nonempty file up to 4 MiB.");
        }

        string name = Path.GetFileName(file.FileName);
        if (name.Length > MAX_NAME || name.Any(char.IsControl) || !_extensions.Contains(Path.GetExtension(name)))
        {
            return Results.BadRequest("Supported formats include CSV, TXT, XLSX, JPEG and PNG.");
        }

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        var id = await store.EnqueueAsync(new(name, stream.ToArray()), ct);
        return Results.Accepted($"{IMPORTS}/{id}", new { id, status = Import.IN_PROGRESS });
    }

    private static async Task<IResult> ReviewAsync(Guid id, Decision decision, ImportStore store, CancellationToken ct)
    {
        if (!decision.Reject && decision.Rows is not { Length: > 0 and <= Roster.MAX_ROWS })
        {
            return Results.BadRequest("Provide shifts to publish.");
        }

        if (!decision.Reject && decision.Rows!.Any(row => row?.EmployeeId?.Contains(char.MinValue) == true))
        {
            return Results.BadRequest("Invalid employee number.");
        }

        var result = decision.Reject ? null : new Proposal(ImportMethod.MANUAL, decision.Rows!);
        var issue = await store.FinishAsync(id, null, result, [new("Operator", "Manual review")], ct);
        return issue is null ? Results.NoContent() : Results.Conflict(issue);
    }

    private const string IMPORTS = "/api/imports";
    private const int MAX_BYTES = 4 * 1024 * 1024;
    private const int MAX_NAME = 200;
    private static readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".csv", ".txt", ".xlsx", ".png", ".jpg", ".jpeg"
    };
}

/// <summary>Manual resolution of a pending submission.</summary>
/// <param name="Reject">Dismiss without publishing.</param>
/// <param name="Rows">Complete replacement schedule for the file.</param>
internal sealed record Decision(bool Reject, Draft[]? Rows);
