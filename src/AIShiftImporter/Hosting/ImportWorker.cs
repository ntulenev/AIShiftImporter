using System.Text;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Hosting;

/// <summary>Polls durable work and isolates failures to the originating job.</summary>
internal sealed class ImportWorker : BackgroundService
{
    /// <summary>Creates a worker with a bounded per-file execution time.</summary>
    /// <param name="queue">Durable lease queue.</param>
    /// <param name="publisher">Atomic publication and review transitions.</param>
    /// <param name="scopes">Creates a reader and its HTTP client for each attempt.</param>
    /// <param name="clock">Clock for idle polling and processing deadlines.</param>
    /// <param name="logger">Host diagnostic log.</param>
    public ImportWorker(IImportQueue queue, IImportPublisher publisher, IServiceScopeFactory scopes,
        IWorkerClock clock, ILogger<ImportWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(publisher);
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentNullException.ThrowIfNull(clock);
        _logger = logger;
        _scopes = scopes;
        _clock = clock;
        _queue = queue;
        _publisher = publisher;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await _queue.ClaimAsync(stoppingToken) is { } job)
                {
                    await ProcessAsync(job, stoppingToken);
                    continue;
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Queue access failed");
            }

            await _clock.WaitForPollAsync(stoppingToken);
        }
    }

    private async Task ProcessAsync(Job job, CancellationToken ct)
    {
        using var timeout = _clock.StartTimeout();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        List<Evidence> trace = [new("Upload received", $"{job.File.Content.Length} bytes · attempt {job.Attempt}")];
        Proposal result;
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            result = job.Attempt > MAX_ATTEMPTS
                ? Proposal.Failure(ImportMethod.Worker, "Too many interrupted attempts.")
                : await scope.ServiceProvider.GetRequiredService<IRosterReader>()
                    .ReadAsync(job, trace, deadline.Token);
        }
        catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException)
        {
            result = new(ImportMethod.File, [], "Check the file format, encoding and reader limits.");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Import {Id} failed with {Error}", job.Id, ex.GetType().Name);
            result = Proposal.Failure(ImportMethod.Agent, ex is OperationCanceledException
                ? "Processing timed out." : "Processing or model request failed.");
        }

        await _publisher.FinishAsync(ImportDecision.Complete(job, result, trace), ct);
    }

    private const int MAX_ATTEMPTS = 3;
    private readonly IImportQueue _queue;
    private readonly IImportPublisher _publisher;
    private readonly IServiceScopeFactory _scopes;
    private readonly IWorkerClock _clock;
    private readonly ILogger<ImportWorker> _logger;
}
