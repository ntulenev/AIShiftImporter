using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.OpenAI;

/// <summary>Owns the provider-specific conversation, HTTP calls and stateless tool replay.</summary>
internal sealed class ResponsesSession : IRosterSession
{
    internal ResponsesSession(IHttpClientFactory http, IOptions<AgentOptions> options, IResponseDecoder decoder,
        object content, bool workbook)
    {
        _http = http;
        _options = options.Value;
        _budget = new SessionBudget(_options);
        _decoder = decoder;
        _workbook = workbook;
        _input = [new { role = "user", content = new[] { content } }];
    }

    /// <inheritdoc />
    public async Task<ModelStep> NextAsync(CancellationToken ct)
    {
        using var span = ImportTelemetry.Traces.StartActivity("model.request");
        try
        {
            return await RequestAsync(ct);
        }
        catch (Exception error) when (error is HttpRequestException or ProcessingException or OperationCanceledException)
        {
            ImportTelemetry.Errors.Add(1);
            span?.SetStatus(System.Diagnostics.ActivityStatusCode.Error);
            throw;
        }
    }

    private async Task<ModelStep> RequestAsync(CancellationToken ct)
    {
        if (_callId is not null)
        {
            throw new InvalidOperationException("Return the requested tool result before the next step.");
        }

        var outputLimit = _budget.OutputLimit;
        var payload = new
        {
            model = _options.Model,
            instructions = _instructions,
            input = _input,
            tools = Toolbox.Definitions(_workbook),
            tool_choice = "required",
            parallel_tool_calls = false,
            max_output_tokens = outputLimit,
            reasoning = new { effort = "none" },
            store = false
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web);
        _budget.Reserve(bytes.Length, outputLimit);
        using var client = _http.CreateClient();
        using var response = await SendAsync(client, bytes, ct);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new ProcessingException(ProcessingFault.Configuration, new HttpRequestException());
        }

        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(ct);
        DecodedResponse decoded;
        try
        {
            decoded = await _decoder.DecodeAsync(body, ct);
        }
        catch (JsonException error)
        {
            throw new ProcessingException(ProcessingFault.ModelResponse, error);
        }

        if (!_budget.Charge(decoded.Step.Tokens))
        {
            return decoded.Step with { Action = new RequestReview(SessionBudget.REASON) };
        }

        _input.AddRange(decoded.Output.Cast<object>());
        _callId = decoded.CallId;
        return decoded.Step;
    }

    /// <inheritdoc />
    public void ReportSheet(Worksheet? sheet) =>
        Report(sheet is null ? "Unknown sheet" : JsonSerializer.Serialize(sheet.Rows));

    /// <inheritdoc />
    public void ReportEmployees(IEnumerable<EmployeeNumber> found, IEnumerable<EmployeeNumber> missing) =>
        Report(JsonSerializer.Serialize(new
        {
            found = found.Select(id => id.Value),
            missing = missing.Select(id => id.Value)
        }));

    private async Task<HttpResponseMessage> SendAsync(HttpClient client, byte[] payload, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
            request.Content = new ByteArrayContent(payload);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            var response = await client.SendAsync(request, ct);
            if (attempt > 1 || RateLimitPolicy.RetryAfter(response) is not { } delay)
            {
                return response;
            }

            response.Dispose();
            ImportTelemetry.Errors.Add(1);
            await Task.Delay(delay, ct);
        }
    }

    private void Report(string output)
    {
        if (_callId is null)
        {
            throw new InvalidOperationException("There is no outstanding tool call.");
        }

        _input.Add(new { type = "function_call_output", call_id = _callId, output });
        _callId = null;
    }

    private static string LoadInstructions()
    {
        using var stream = typeof(ResponsesSession).Assembly.GetManifestResourceStream(
            $"OpenAI.Instructions.{AgentOptions.PROMPT_VERSION}.md")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static readonly string _instructions = LoadInstructions();
    private static readonly Uri _endpoint = new("https://api.openai.com/v1/responses");
    private readonly IHttpClientFactory _http;
    private readonly SessionBudget _budget;
    private readonly AgentOptions _options;
    private readonly IResponseDecoder _decoder;
    private readonly bool _workbook;
    private readonly List<object> _input;
    private string? _callId;
}
