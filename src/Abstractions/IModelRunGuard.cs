using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Prevents an interrupted inference from being silently restarted.</summary>
public interface IModelRunGuard
{
    /// <summary>Marks an active lease before the first potentially billable operation.</summary>
    /// <param name="job">Current lease.</param>
    /// <param name="ct">Processing deadline.</param>
    Task<bool> TryStartAsync(IProcessingAttempt job, CancellationToken ct);
}
