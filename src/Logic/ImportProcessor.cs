using System.Text;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Microsoft.Extensions.Logging;

namespace AIShiftImporter.Logic;

/// <summary>Processes one worker lease and sends its outcome to the transactional publisher.</summary>
public sealed class ImportProcessor : IImportProcessor
{
    /// <summary>Creates a processor scoped to one attempt.</summary>
    /// <param name="reader">Chooses the reader for the schedule.</param>
    /// <param name="publisher">Commits a decision only for the current lease.</param>
    /// <param name="clock">Starts a deadline for document processing.</param>
    /// <param name="logger">Diagnostics for processing failures.</param>
    public ImportProcessor(IRosterReader reader, IImportPublisher publisher, IProcessingTimeout clock,
        ILogger<ImportProcessor> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(publisher);
        ArgumentNullException.ThrowIfNull(clock);
        _logger = logger;
        _reader = reader;
        _publisher = publisher;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task ProcessAsync(Job job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        ct.ThrowIfCancellationRequested();
        using var timeout = _clock.StartTimeout();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        Proposal result;
        try
        {
            result = job.Attempt.Value > MAX_ATTEMPTS
                ? Proposal.Failure(ImportMethod.Worker, "Too many interrupted attempts.")
                : await _reader.ReadAsync(job, deadline.Token);
        }
        catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException)
        {
            result = Proposal.Review(ImportMethod.File, "Check the file format, encoding and reader limits.");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Import {Id} failed with {Error}", job.Id, ex.GetType().Name);
            result = Proposal.Failure(ImportMethod.Agent, ex is OperationCanceledException
                ? "Processing timed out." : "Processing or model request failed.");
        }

        var publication = await _publisher.FinishAsync(job.Complete(result), ct);
        if (!publication.Succeeded)
        {
            _logger.LogInformation("Import {Id} attempt {Attempt} was superseded", job.Id, job.Attempt.Value);
        }
    }

    private const int MAX_ATTEMPTS = 3;
    private readonly IRosterReader _reader;
    private readonly IImportPublisher _publisher;
    private readonly IProcessingTimeout _clock;
    private readonly ILogger<ImportProcessor> _logger;
}
