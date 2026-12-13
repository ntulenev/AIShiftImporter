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
    /// <param name="reader">Reader selection policy.</param>
    /// <param name="logger">Host diagnostic log.</param>
    public ImportWorker(ImportStore store, RosterReader reader, ILogger<ImportWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(reader);
        _logger = logger;
        _reader = reader;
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

            await Task.Delay(_pollInterval, stoppingToken);
        }
    }

    private async Task ProcessAsync(Job job, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(_deadline);
        List<Evidence> trace = [new("Файл принят", $"{job.File.Content.Length} байт · попытка {job.Attempt}")];
        Proposal result;
        try
        {
            result = job.Attempt > MAX_ATTEMPTS
                ? new("worker", [], "Исчерпан лимит повторных запусков.", true)
                : await _reader.ReadAsync(job.File, trace, deadline.Token);
        }
        catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException)
        {
            result = new("file", [], "Не удалось прочитать файл. Проверьте формат и кодировку.");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Import {Id} failed with {Error}", job.Id, ex.GetType().Name);
            result = new("agent", [], ex is OperationCanceledException
                ? "Превышено время разбора." : "Ошибка обработки файла или запроса к модели.", true);
        }

        await _store.FinishAsync(job.Id, job.Attempt, result, trace, ct);
    }

    private const int MAX_ATTEMPTS = 3;
    private static readonly TimeSpan _deadline = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(1);
    private readonly ImportStore _store;
    private readonly RosterReader _reader;
    private readonly ILogger<ImportWorker> _logger;
}
