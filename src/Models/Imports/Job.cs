namespace AIShiftImporter.Models;

/// <summary>A single attempt to process an upload, with its own append-only history.</summary>
public sealed class Job : IProcessingAttempt
{
    /// <summary>Starts the history for a newly claimed attempt.</summary>
    /// <param name="id">Original import identifier.</param>
    /// <param name="attempt">Positive lease number assigned by the queue.</param>
    /// <param name="file">Original schedule.</param>
    public Job(Guid id, AttemptNumber attempt, Upload file)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(file);
        Id = id;
        Attempt = attempt;
        File = file;
        Trace.Append(new("Upload received", $"{file.Content.Length} bytes · attempt {attempt.Value}"));
    }

    /// <summary>Closes this attempt and captures its evidence for the publication transaction.</summary>
    /// <param name="proposal">Final outcome from the selected reader.</param>
    public ImportDecision Complete(Proposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        return ImportDecision.Complete(this, proposal);
    }

    /// <summary>Gets the import identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the current lease number.</summary>
    public AttemptNumber Attempt { get; }

    /// <summary>Gets the original upload.</summary>
    public Upload File { get; }

    /// <summary>Gets the processing history specific to this attempt.</summary>
    public ProcessingTrace Trace { get; } = new();
}
