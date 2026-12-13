using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Durable submission boundary for partner uploads.</summary>
public interface IImportInbox
{
    /// <summary>Durably queues one file before acknowledging it.</summary>
    /// <param name="file">Validated upload.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<Guid> EnqueueAsync(Upload file, CancellationToken ct);
}
