using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace AIShiftImporter.Abstractions;

/// <summary>Shared trace and metric instruments with bounded, document-free dimensions.</summary>
public static class ImportTelemetry
{
    /// <summary>Gets the tracing source for importer operations.</summary>
    public static ActivitySource Traces { get; } = new(NAME);

    private static Meter Instruments { get; } = new(NAME);

    /// <summary>Gets the latest number of claimable jobs.</summary>
    public static Gauge<long> Ready { get; } = Instruments.CreateGauge<long>("import.queue.ready");

    /// <summary>Gets the time elapsed from submission to claim.</summary>
    public static Histogram<double> Wait { get; } = Instruments.CreateHistogram<double>("import.queue.wait", "s");

    /// <summary>Gets the elapsed execution time per attempt.</summary>
    public static Histogram<double> Duration { get; } = Instruments.CreateHistogram<double>("import.duration", "s");

    /// <summary>Gets the count of unsuccessful model requests.</summary>
    public static Counter<long> Errors { get; } = Instruments.CreateCounter<long>("import.model.errors");

    /// <summary>Gets the reported token total across responses.</summary>
    public static Counter<long> Tokens { get; } = Instruments.CreateCounter<long>("import.model.tokens");

    /// <summary>Stable instrumentation scope shared by the host and adapters.</summary>
    public const string NAME = "AIShiftImporter";
}
