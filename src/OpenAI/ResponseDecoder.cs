using System.Collections.Immutable;
using System.Text.Json;
using AIShiftImporter.Models;

namespace AIShiftImporter.OpenAI;

/// <summary>Decodes the Responses envelope and the nested arguments of the requested tool.</summary>
public sealed class ResponseDecoder : IResponseDecoder
{
    /// <inheritdoc />
    public async Task<DecodedResponse> DecodeAsync(Stream body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var root = await JsonSerializer.DeserializeAsync<JsonElement>(body, cancellationToken: ct);
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Review(new(null, null, null), "Invalid response. Check the original file.");
        }

        root.TryGetProperty("usage", out var usage);
        var tokens = new TokenCounts(Count(usage, "input_tokens"), Count(usage, "output_tokens"),
            Count(usage, "total_tokens"));
        if (Text(root, "status") != COMPLETED || !root.TryGetProperty("output", out var items)
            || items.ValueKind != JsonValueKind.Array)
        {
            return Review(tokens, "Incomplete response. Check the original file.");
        }

        var output = items.EnumerateArray().ToImmutableArray();
        var calls = output.Where(item => Text(item, "type") == FUNCTION_CALL).ToArray();
        if (calls.Length != 1)
        {
            return Review(tokens, "Expected one tool call per step.");
        }

        var call = calls[0];
        var id = Text(call, "call_id");
        var name = Text(call, "name");
        var arguments = Text(call, "arguments");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || arguments is null)
        {
            return Review(tokens, INVALID_ARGUMENTS);
        }

        try
        {
            var args = JsonSerializer.Deserialize<JsonElement>(arguments);
            if (!SafeArguments(args) || name.Contains(char.MinValue) || id.Contains(char.MinValue))
            {
                return Review(tokens, INVALID_ARGUMENTS);
            }

            var action = ReadAction(name, args);
            return new(new(action, name, tokens), id, output);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            // A malformed function call still incurred the usage reported by the provider.
            return Review(tokens, INVALID_ARGUMENTS);
        }
    }

    private static bool SafeArguments(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() is { } text && !text.Contains(char.MinValue),
        JsonValueKind.Array => value.EnumerateArray().All(SafeArguments),
        JsonValueKind.Object => value.EnumerateObject().All(property => SafeArguments(property.Value)),
        _ => true
    };

    private static RosterAction ReadAction(string name, JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object)
        {
            return new RequestReview(INVALID_ARGUMENTS);
        }

        switch (name)
        {
            case Toolbox.READ when Text(args, "sheet") is { } sheet:
                return new ReadSheet(sheet);
            case Toolbox.LOOKUP when args.TryGetProperty("ids", out var ids):
                var values = ids.Deserialize<string[]>();
                if (values is null || values.Any(value => !EmployeeNumber.IsValid(value)))
                {
                    return new RequestReview("Check the employee numbers in the file.");
                }

                return new LookupEmployees([.. values.Select(id => new EmployeeNumber(id)).Distinct()]);
            case Toolbox.FINISH when args.TryGetProperty("rows", out var data)
                && Text(args, "evidence") is { } evidence && Text(args, "issue") is { } issue:
                var rows = data.Deserialize<Draft[]>(JsonSerializerOptions.Web);
                if (rows is null || rows.Any(row => row is null))
                {
                    return new RequestReview(INVALID_ARGUMENTS);
                }

                var proofs = data.EnumerateArray().Select(row => row.TryGetProperty("evidence", out var proof)
                    ? proof.Deserialize<ShiftEvidence>(JsonSerializerOptions.Web) : null);
                return new SubmitRoster([.. rows], evidence, issue, [.. proofs]);
            case Toolbox.READ or Toolbox.LOOKUP or Toolbox.FINISH:
                return new RequestReview(INVALID_ARGUMENTS);
            default:
                return new RequestReview("Unknown tool requested.");
        }
    }

    private static DecodedResponse Review(TokenCounts tokens, string reason) =>
        new(new(new RequestReview(reason), "Review", tokens), null, []);

    private static string? Text(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Count(JsonElement usage, string name) =>
        usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int count) && count >= 0 ? count : null;

    private const string INVALID_ARGUMENTS = "Invalid tool arguments. Check the original file.";
    private const string COMPLETED = "completed";
    private const string FUNCTION_CALL = "function_call";
}
