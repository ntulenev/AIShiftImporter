using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Exclusive work leases for background processing.</summary>
public interface IJobClaimer
{
    /// <summary>Reclaims expired work while skipping rows held by other workers.</summary>
    /// <param name="ct">Worker shutdown signal.</param>
    Task<ClaimedJob?> ClaimAsync(CancellationToken ct);
}
