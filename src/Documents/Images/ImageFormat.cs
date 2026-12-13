using System.Net.Mime;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Documents;

/// <summary>Checks image signatures before allowing model inspection.</summary>
public sealed class ImageFormat : IDocumentFormat
{
    /// <inheritdoc />
    public RosterDocument? TryOpen(Upload file, ProcessingTrace trace, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(trace);
        ct.ThrowIfCancellationRequested();
        if (Path.GetExtension(file.Name).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg"))
        {
            return null;
        }

        bool png = file.Content.StartsWith(_png);
        if (!png && !file.Content.StartsWith(_jpeg))
        {
            throw new InvalidDataException("Unsupported image signature.");
        }

        var mime = png ? MediaTypeNames.Image.Png : MediaTypeNames.Image.Jpeg;
        trace.Append(new("inspect_image", $"Roster image · {mime}"));
        return new(file, mime);
    }

    private static readonly byte[] _png = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] _jpeg = [255, 216, 255];
}
