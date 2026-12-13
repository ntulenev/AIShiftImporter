using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Durable submission boundary for partner uploads.</summary>
public interface IImportInbox
{
    /// <summary>Durably queues one file before acknowledging it.</summary>
    /// <param name="file">Validated upload.</param>
    /// <param name="key">Optional stable client request identifier.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<ImportReceipt> EnqueueAsync(Upload file, IdempotencyKey? key, CancellationToken ct);
}
