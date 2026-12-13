using System.Text;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using AIShiftImporter.Persistence;

namespace AIShiftImporter.Hosting;

/// <summary>Polls durable work and isolates failures to the originating job.</summary>
internal sealed class ImportWorker : BackgroundService
{
    /// <summary>Creates a worker with a bounded per-file execution time.</summary>
    /// <param name="store">Durable queue and publisher.</param>
    /// <param name="scopes">Creates a reader and its HTTP client for each attempt.</param>
    /// <param name="clock">Clock for idle polling and processing deadlines.</param>
    /// <param name="logger">Host diagnostic log.</param>
    public ImportWorker(ImportStore store, IServiceScopeFactory scopes, TimeProvider clock,
        ILogger<ImportWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentNullException.ThrowIfNull(clock);
        _logger = logger;
        _scopes = scopes;
        _clock = clock;
        _store = store;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await _store.ClaimAsync(stoppingToken) is { } job)
                {
                    await ProcessAsync(job, stoppingToken);
                    continue;
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Queue access failed");
            }

            await Task.Delay(_pollInterval, _clock, stoppingToken);
        }
    }

    private async Task ProcessAsync(Job job, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(_deadline, _clock);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        List<Evidence> trace = [new("Upload received", $"{job.File.Content.Length} bytes · attempt {job.Attempt}")];
        Proposal result;
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            result = job.Attempt > MAX_ATTEMPTS
                ? new(ImportMethod.WORKER, [], "Too many interrupted attempts.", Failed: true)
                : await scope.ServiceProvider.GetRequiredService<RosterReader>().ReadAsync(job, trace, deadline.Token);
        }
        catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException)
        {
            result = new(ImportMethod.FILE, [], "Check the file format, encoding and reader limits.");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Import {Id} failed with {Error}", job.Id, ex.GetType().Name);
            result = new(ImportMethod.AGENT, [], ex is OperationCanceledException
                ? "Processing timed out." : "Processing or model request failed.", Failed: true);
        }

        await _store.FinishAsync(job.Id, job.Attempt, result, trace, ct);
    }

    private const int MAX_ATTEMPTS = 3;
    private static readonly TimeSpan _deadline = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(1);
    private readonly ImportStore _store;
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _clock;
    private readonly ILogger<ImportWorker> _logger;
}
