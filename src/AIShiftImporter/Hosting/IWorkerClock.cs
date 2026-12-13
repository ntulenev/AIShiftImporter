namespace AIShiftImporter.Hosting;

/// <summary>Controls the queue polling interval and the deadline for each attempt.</summary>
internal interface IWorkerClock
{
    /// <summary>Waits before checking the queue again.</summary>
    /// <param name="ct">Host shutdown signal.</param>
    Task WaitForPollAsync(CancellationToken ct);

    /// <summary>Starts a disposable timer for one attempt.</summary>
    CancellationTokenSource StartTimeout();
}
