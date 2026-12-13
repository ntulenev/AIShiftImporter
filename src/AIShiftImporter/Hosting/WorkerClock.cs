using AIShiftImporter.Abstractions;

namespace AIShiftImporter.Hosting;

/// <summary>Uses the system clock for idle polling and per-file timeouts.</summary>
internal sealed class WorkerClock : IPollDelay, IProcessingTimeout
{
    /// <inheritdoc />
    public Task WaitForPollAsync(CancellationToken ct) => Task.Delay(_pollInterval, TimeProvider.System, ct);

    /// <inheritdoc />
    public CancellationTokenSource StartTimeout() => new(_deadline, TimeProvider.System);

    private static readonly TimeSpan _deadline = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(1);
}
