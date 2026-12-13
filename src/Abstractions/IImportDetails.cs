using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Polling state, draft rows and audit trail for one import.</summary>
public interface IImportDetails
{
    /// <summary>Reads one import without loading its binary payload.</summary>
    /// <param name="id">Polling identifier.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<Import?> GetAsync(Guid id, CancellationToken ct);
}
