namespace AIShiftImporter.Persistence;

/// <summary>Clears original attachments while keeping decisions and usage available.</summary>
public interface ISourceRetention
{
    /// <summary>Expires one bounded batch of closed imports.</summary>
    /// <param name="days">Minimum age since the final decision.</param>
    /// <param name="ct">Host shutdown signal.</param>
    Task<int> ExpireAsync(int days, CancellationToken ct);
}
