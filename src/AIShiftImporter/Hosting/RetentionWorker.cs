using AIShiftImporter.Persistence;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Hosting;

/// <summary>Runs optional attachment cleanup on startup and once per hour.</summary>
internal sealed class RetentionWorker : BackgroundService
{
    /// <summary>Creates a cleanup worker for this host.</summary>
    /// <param name="store">Bounded storage cleanup.</param>
    /// <param name="options">Configured storage lifetime.</param>
    /// <param name="logger">Cleanup diagnostics.</param>
    public RetentionWorker(ISourceRetention store, IOptions<RetentionOptions> options, ILogger<RetentionWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(options);
        _logger = logger;
        _store = store;
        _days = options.Value.Days;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_days == 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(_interval);
        do
        {
            try
            {
                while (await _store.ExpireAsync(_days, stoppingToken) > 0)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                }
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(error, "Original document cleanup failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private static readonly TimeSpan _interval = TimeSpan.FromHours(1);
    private readonly ILogger<RetentionWorker> _logger;
    private readonly ISourceRetention _store;
    private readonly int _days;
}
