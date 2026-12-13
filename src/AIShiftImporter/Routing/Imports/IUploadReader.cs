namespace AIShiftImporter.Routing;

/// <summary>Reads one partner schedule from the HTTP form without queuing it.</summary>
internal interface IUploadReader
{
    /// <summary>Validates the request and captures its attachment.</summary>
    /// <param name="request">Incoming multipart request.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<UploadReadResult> ReadAsync(HttpRequest request, CancellationToken ct);
}
