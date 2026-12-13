namespace Importer.Tests.Hosting;

internal static class Composition
{
    internal static string BenchmarkSample => Environment.GetEnvironmentVariable("AI_BENCHMARK_SAMPLE") switch
    {
        null or "" or "first" => "first",
        "repeat" => "repeat",
        "holdout" => "holdout",
        "validation" => "validation",
        _ => throw new InvalidOperationException("Unknown benchmark sample.")
    };

    internal static bool LiveBenchmark => Environment.GetEnvironmentVariable("AI_BENCHMARK_LIVE") == "1";

    internal static bool LiveEvaluation => Environment.GetEnvironmentVariable("AI_EVAL_LIVE") == "1";

    internal static string EvaluationKey => Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "";

    internal static int EvaluationLimit(string name) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value > 0
            ? value : throw new InvalidOperationException($"Set a positive {name}.");

    internal static bool RunPostgresTests => Environment.GetEnvironmentVariable("RUN_POSTGRES_TESTS") == "1";
}
