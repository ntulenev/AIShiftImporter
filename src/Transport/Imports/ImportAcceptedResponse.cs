namespace AIShiftImporter.Transport;

/// <summary>Receipt returned as soon as the upload is queued.</summary>
/// <param name="Id">Polling identifier.</param>
public sealed record ImportAcceptedResponse(Guid Id)
{
    /// <summary>Gets the initial polling state.</summary>
    public string Status => IN_PROGRESS;

    internal const string IN_PROGRESS = "in_progress";
}
