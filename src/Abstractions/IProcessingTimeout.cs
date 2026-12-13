namespace AIShiftImporter.Abstractions;

/// <summary>Per-attempt deadline independent of queue polling.</summary>
public interface IProcessingTimeout
{
    /// <summary>Starts a disposable timer for one attempt.</summary>
    CancellationTokenSource StartTimeout();
}
