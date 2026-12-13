using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Original upload bytes for inspection or download.</summary>
public interface IImportSource
{
    /// <summary>Retrieves a report for manual inspection.</summary>
    /// <param name="id">Job identifier.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<Upload?> SourceAsync(Guid id, CancellationToken ct);
}
