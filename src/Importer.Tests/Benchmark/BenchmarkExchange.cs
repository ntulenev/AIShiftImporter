using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Importer.Tests.Benchmark;

internal sealed class BenchmarkExchange : HttpMessageHandler, IHttpClientFactory
{
    internal BenchmarkExchange(string? captureDirectory = null)
    {
        _capture = captureDirectory;
        if (captureDirectory is not null)
        {
            _provider = new HttpMessageInvoker(new HttpClientHandler { AllowAutoRedirect = false });
        }
    }

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    internal void Begin(string file, IEnumerable<BenchmarkTurn> replay)
    {
        _file = file;
        _replay = new(replay);
        _turns.Clear();
    }

    internal BenchmarkTurn[] Finish()
    {
        if (_failed || _replay.Count != 0)
        {
            throw new InvalidOperationException($"Incomplete exchange for {_file}. Last HTTP status {_status}.");
        }

        return [.. _turns];
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (_failed)
        {
            throw new InvalidOperationException("A previous exchange failed.");
        }

        _failed = true;
        _status = null;
        var body = await request.Content!.ReadAsByteArrayAsync(ct);
        using var payload = JsonDocument.Parse(body);
        var root = payload.RootElement;
        if (root.GetProperty("model").GetString() != MODEL || root.GetProperty("store").GetBoolean()
            || request.RequestUri?.AbsoluteUri != "https://api.openai.com/v1/responses")
        {
            throw new InvalidOperationException("Unexpected request settings.");
        }

        _budget.Check(body.Length, root.GetProperty("max_output_tokens").GetInt32());
        if (_provider is null)
        {
            var next = _replay.Dequeue();
            _turns.Add(next);
            _budget.Reconcile(next);
            _failed = false;
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(next.Replay(_turns.Count)) };
        }

        var response = await _provider.SendAsync(request, ct);
        try
        {
            _status = (int)response.StatusCode;
            response.EnsureSuccessStatusCode();
            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            using var envelope = JsonDocument.Parse(bytes);
            var turn = BenchmarkTurn.Capture(envelope.RootElement);
            _turns.Add(turn);
            var path = Path.Combine(_capture!, _file + ".json");
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(_turns, BenchmarkTests.Json), ct);
            _budget.Reconcile(turn);
            _failed = false;
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _provider?.Dispose();
        }

        base.Dispose(disposing);
    }

    internal const string MODEL = "gpt-5.4-mini";
    private readonly BenchmarkBudget _budget = new();
    private readonly List<BenchmarkTurn> _turns = [];
    private readonly HttpMessageInvoker? _provider;
    private readonly string? _capture;
    private Queue<BenchmarkTurn> _replay = [];
    private string _file = "";
    private int? _status;
    private bool _failed;
}
