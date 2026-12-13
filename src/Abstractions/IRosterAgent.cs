using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Resolves unfamiliar partner documents into candidate rows.</summary>
public interface IRosterAgent
{
    /// <summary>Reads evidence without modifying the schedule.</summary>
    /// <param name="job">Claimed partner report and attempt number.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task<Proposal> ExtractAsync(IProcessingAttempt job, CancellationToken ct);
}
