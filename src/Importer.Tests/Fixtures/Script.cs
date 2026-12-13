using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Importer.Tests;

internal sealed class Script : HttpMessageHandler, IHttpClientFactory
{
    internal Script((string Name, object Args)[] calls)
    {
        ArgumentNullException.ThrowIfNull(calls);
        _calls = calls;
    }

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
        var input = body.GetProperty("input");
        body.GetProperty("store").GetBoolean().Should().BeFalse();
        input.GetArrayLength().Should().Be(1 + 2 * _index);
        if (_index > 0)
        {
            var previous = input[input.GetArrayLength() - 1];
            previous.GetProperty("type").GetString().Should().Be("function_call_output");
            LastToolResult = previous.GetProperty("output").GetString();
        }

        var (name, args) = _calls[_index++];
        return new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                status = "completed",
                usage = new { input_tokens = 100, output_tokens = 23, total_tokens = 123 },
                output = new[] { new
                {
                    type = "function_call", call_id = $"id{_index}", name,
                    arguments = JsonSerializer.Serialize(args, JsonSerializerOptions.Web)
                } }
            })
        };
    }

    internal string? LastToolResult { get; private set; }

    private readonly (string Name, object Args)[] _calls;
    private int _index;
}
