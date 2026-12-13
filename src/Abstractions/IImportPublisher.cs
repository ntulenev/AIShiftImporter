using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Commits worker decisions and manual reviews atomically.</summary>
public interface IImportPublisher
{
    /// <summary>Commits a worker result or a manual resolution if its precondition still holds.</summary>
    /// <param name="decision">Worker completion, manual correction or rejection.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task<PublicationResult> FinishAsync(ImportDecision decision, CancellationToken ct);
}
