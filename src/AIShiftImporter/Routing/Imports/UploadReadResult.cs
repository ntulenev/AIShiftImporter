using AIShiftImporter.Models;

namespace AIShiftImporter.Routing;

/// <summary>Either a validated upload or a form error suitable for the sender.</summary>
internal sealed class UploadReadResult
{
    internal UploadReadResult(Upload file) => File = file ?? throw new ArgumentNullException(nameof(file));

    internal UploadReadResult(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        Error = error;
    }

    internal Upload? File { get; }

    internal string? Error { get; }
}
