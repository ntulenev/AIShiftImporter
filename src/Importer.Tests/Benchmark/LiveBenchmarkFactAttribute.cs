using Importer.Tests.Hosting;
using Xunit;

namespace Importer.Tests.Benchmark;

internal sealed class LiveBenchmarkFactAttribute : FactAttribute
{
    public LiveBenchmarkFactAttribute()
    {
        if (!Composition.RunPostgresTests || !Composition.LiveBenchmark)
        {
            Skip = "The paid paired run requires RUN_POSTGRES_TESTS=1 and AI_BENCHMARK_LIVE=1.";
        }
    }
}
