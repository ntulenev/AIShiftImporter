using System.Text.Json;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.OpenAI;

/// <summary>Creates a separate Responses API conversation for every upload.</summary>
public sealed class ResponsesModel : IRosterModel
{
    /// <summary>Configures the provider without storing conversation data in the shared client.</summary>
    /// <param name="http">Pooled HTTP client factory.</param>
    /// <param name="options">Provider credentials and model selection.</param>
    /// <param name="decoder">Response and tool argument decoder.</param>
    public ResponsesModel(IHttpClientFactory http, IOptions<AgentOptions> options, IResponseDecoder decoder)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(decoder);
        _http = http;
        _options = options;
        _decoder = decoder;
    }

    /// <inheritdoc />
    public IRosterSession FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Split(LINE_BREAK)
            .Select((value, index) => new { line = index + 1, text = value.Trim() })
            .Where(item => item.text.Length != 0);
        return StartText(JsonSerializer.Serialize(new { lines }), workbook: false);
    }

    /// <inheritdoc />
    public IRosterSession FromWorkbook(IEnumerable<string> names) =>
        StartText(JsonSerializer.Serialize(new { sheets = names }), workbook: true);

    /// <inheritdoc />
    public IRosterSession FromImage(Upload file, string mediaType)
    {
        ArgumentNullException.ThrowIfNull(file);
        var part = new
        {
            type = "input_image",
            image_url = $"data:{mediaType};base64,{Convert.ToBase64String(file.Content)}"
        };
        return new ResponsesSession(_http, _options, _decoder, part, workbook: false);
    }

    private IRosterSession StartText(string text, bool workbook) =>
        new ResponsesSession(_http, _options, _decoder, new { type = "input_text", text }, workbook);

    private const char LINE_BREAK = '\n';
    private readonly IHttpClientFactory _http;
    private readonly IOptions<AgentOptions> _options;
    private readonly IResponseDecoder _decoder;
}
