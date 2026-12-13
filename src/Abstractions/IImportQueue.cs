using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Accepts uploaded schedules and issues worker leases.</summary>
public interface IImportQueue
{
    /// <summary>Durably queues one file before acknowledging it.</summary>
    /// <param name="file">Validated upload.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<Guid> EnqueueAsync(Upload file, CancellationToken ct);

    /// <summary>Reclaims expired work while skipping rows held by other workers.</summary>
    /// <param name="ct">Worker shutdown signal.</param>
    Task<Job?> ClaimAsync(CancellationToken ct);
}
