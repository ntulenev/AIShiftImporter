using System.Diagnostics;
using AIShiftImporter.Abstractions;

namespace AIShiftImporter.Hosting;

/// <summary>Polls durable work and isolates failures to the originating job.</summary>
internal sealed class ImportWorker : BackgroundService
{
    /// <summary>Creates a queue poller with a fresh scope for each claim.</summary>
    /// <param name="queue">Durable lease queue.</param>
    /// <param name="scopes">Creates one processor scope per attempt.</param>
    /// <param name="clock">Clock for idle polling.</param>
    /// <param name="logger">Host diagnostic log.</param>
    public ImportWorker(IJobClaimer queue, IServiceScopeFactory scopes, IPollDelay clock,
        ILogger<ImportWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentNullException.ThrowIfNull(clock);
        _logger = logger;
        _scopes = scopes;
        _clock = clock;
        _queue = queue;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await _queue.ClaimAsync(stoppingToken) is { } delivery)
                {
                    var job = delivery.Job;
                    ActivityContext.TryParse(delivery.Parent, null, isRemote: true, out var parent);
                    using var span = ImportTelemetry.Traces.StartActivity("import.process", ActivityKind.Consumer, parent);
                    span?.SetTag("import.id", job.Id.ToString());
                    span?.SetTag("import.attempt", job.Attempt.Value);
                    ImportTelemetry.Wait.Record(delivery.Age.TotalSeconds);
                    var started = Stopwatch.GetTimestamp();
                    await using var scope = _scopes.CreateAsyncScope();
                    var processor = scope.ServiceProvider.GetRequiredService<IImportProcessor>();
                    try
                    {
                        await processor.ProcessAsync(job, stoppingToken);
                    }
                    catch
                    {
                        span?.SetStatus(ActivityStatusCode.Error);
                        throw;
                    }
                    finally
                    {
                        ImportTelemetry.Duration.Record(Stopwatch.GetElapsedTime(started).TotalSeconds);
                    }

                    continue;
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Import worker iteration failed");
            }

            await _clock.WaitForPollAsync(stoppingToken);
        }
    }

    private readonly IJobClaimer _queue;
    private readonly IServiceScopeFactory _scopes;
    private readonly IPollDelay _clock;
    private readonly ILogger<ImportWorker> _logger;
}
