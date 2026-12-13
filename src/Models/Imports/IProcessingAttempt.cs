namespace AIShiftImporter.Models;

/// <summary>Reader access to one leased upload. Only the worker can complete the job.</summary>
public interface IProcessingAttempt
{
    /// <summary>Gets the import identifier for billing.</summary>
    Guid Id { get; }

    /// <summary>Gets the lease number for billing.</summary>
    AttemptNumber Attempt { get; }

    /// <summary>Gets the original file for inspection.</summary>
    Upload File { get; }

    /// <summary>Gets the history to which a reader may append observations.</summary>
    ProcessingTrace Trace { get; }
}
