using System.Text.Json;

namespace Importer.Tests;

internal sealed class EvaluationClient(int allowance) : DelegatingHandler(
    new HttpClientHandler { AllowAutoRedirect = false }), IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
        using var payload = JsonDocument.Parse(bytes);
        var reserve = checked(bytes.Length + FRAMING_ALLOWANCE +
            payload.RootElement.GetProperty("max_output_tokens").GetInt32());
        if (reserve > allowance)
        {
            throw new InvalidOperationException("Live evaluation reservation exhausted.");
        }

        allowance -= reserve;
        return await base.SendAsync(request, ct);
    }

    private const int FRAMING_ALLOWANCE = 1024;
}
