using System.Text.Json;

namespace Importer.Tests.Benchmark;

internal sealed record BenchmarkTurn(string Model, string Status, string Tool, string Arguments,
    int Input, int Cached, int Output, int Total)
{
    internal static BenchmarkTurn Capture(JsonElement response)
    {
        var usage = response.GetProperty("usage");
        var call = response.GetProperty("output").EnumerateArray()
            .SingleOrDefault(item => item.GetProperty("type").GetString() == "function_call");
        var called = call.ValueKind == JsonValueKind.Object;
        return new(response.GetProperty("model").GetString()!, response.GetProperty("status").GetString()!,
            called ? call.GetProperty("name").GetString()! : "",
            called ? call.GetProperty("arguments").GetString()! : "",
            usage.GetProperty("input_tokens").GetInt32(),
            usage.GetProperty("input_tokens_details").GetProperty("cached_tokens").GetInt32(),
            usage.GetProperty("output_tokens").GetInt32(), usage.GetProperty("total_tokens").GetInt32());
    }

    internal object Replay(int index) => new
    {
        status = Status,
        usage = new { input_tokens = Input, output_tokens = Output, total_tokens = Total },
        output = Tool.Length == 0 ? Array.Empty<object>() : [new
        {
            type = "function_call", call_id = $"replay-{index}", name = Tool, arguments = Arguments
        }]
    };

    internal decimal CostUsd => BenchmarkBudget.Price(Input, Cached, Output);
}
