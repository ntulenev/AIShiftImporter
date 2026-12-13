namespace AIShiftImporter.Abstractions;

/// <summary>Idle interval between queue polls.</summary>
public interface IPollDelay
{
    /// <summary>Waits before checking the queue again.</summary>
    /// <param name="ct">Host shutdown signal.</param>
    Task WaitForPollAsync(CancellationToken ct);
}
