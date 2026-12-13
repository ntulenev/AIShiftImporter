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
        catch (InvalidDataException)
        {
            result = Proposal.Review(ImportMethod.File, "Check the file format, encoding and reader limits.");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var fault = ex switch
            {
                ProcessingException error => error.Fault,
                OperationCanceledException when timeout.IsCancellationRequested => ProcessingFault.Deadline,
                OperationCanceledException => ProcessingFault.ModelTimeout,
                HttpRequestException => ProcessingFault.ModelRequest,
                _ => ProcessingFault.Internal
            };
            _logger.LogWarning("Import {Id} failed during {Fault} with {Error}", job.Id, fault,
                ex.GetBaseException().GetType().Name);
            result = Failure(fault);
        }

        var publication = await _publisher.FinishAsync(job.Complete(result), ct);
        if (!publication.Succeeded)
        {
            _logger.LogInformation("Import {Id} attempt {Attempt} was superseded", job.Id, job.Attempt.Value);
        }
    }

    private static Proposal Failure(ProcessingFault fault) => fault switch
    {
        ProcessingFault.Configuration => Proposal.Failure(ImportMethod.Agent, "Check the model credentials."),
        ProcessingFault.Directory => Proposal.Failure(ImportMethod.Worker, "Employee lookup failed."),
        ProcessingFault.Accounting => Proposal.Failure(ImportMethod.Worker, "Token usage could not be saved."),
        ProcessingFault.ModelResponse => Proposal.Failure(ImportMethod.Agent, "Invalid model response."),
        ProcessingFault.ModelRequest => Proposal.Failure(ImportMethod.Agent, "Model request failed."),
        ProcessingFault.ModelTimeout => Proposal.Failure(ImportMethod.Agent, "Model request timed out."),
        ProcessingFault.Deadline => Proposal.Failure(ImportMethod.Worker, "Processing timed out."),
        _ => Proposal.Failure(ImportMethod.Worker, "Import processing failed.")
    };

    private const int MAX_ATTEMPTS = 3;
    private readonly IRosterReader _reader;
    private readonly IImportPublisher _publisher;
    private readonly IProcessingTimeout _clock;
    private readonly ILogger<ImportProcessor> _logger;
}
