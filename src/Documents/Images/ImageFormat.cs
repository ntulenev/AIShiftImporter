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
        if (png ? !HasPngFrame(file.Content) : !HasJpegFrame(file.Content))
        {
            throw new InvalidDataException("Unsupported or incomplete image.");
        }

        var mime = png ? MediaTypeNames.Image.Png : MediaTypeNames.Image.Jpeg;
        trace.Append(new("inspect_image", $"Roster image · {mime}"));
        return new(file, mime);
    }

    // Check framing before a paid request. The model provider decodes the pixel data.
    private static bool HasPngFrame(ReadOnlySpan<byte> content)
    {
        var chunks = content[_png.Length..];
        bool header = false;
        bool pixels = false;
        while (chunks.Length >= CHUNK_OVERHEAD)
        {
            uint length = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(chunks);
            if (length > chunks.Length - CHUNK_OVERHEAD)
            {
                return false;
            }

            var type = chunks.Slice(sizeof(uint), sizeof(uint));
            if (!header)
            {
                if (!type.SequenceEqual("IHDR"u8) || length != HEADER_LENGTH)
                {
                    return false;
                }

                header = true;
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                return pixels && length == 0;
            }

            pixels |= type.SequenceEqual("IDAT"u8) && length > 0;
            chunks = chunks[(CHUNK_OVERHEAD + (int)length)..];
        }

        return false;
    }

    private static bool HasJpegFrame(ReadOnlySpan<byte> content)
    {
        if (!content.StartsWith(_jpeg))
        {
            return false;
        }

        int scan = content.IndexOf(_scan);
        return scan > 0 && content[(scan + _scan.Length)..].IndexOf(_end) > 0;
    }

    private const int CHUNK_OVERHEAD = sizeof(uint) * 3;
    private const int HEADER_LENGTH = 13;
    private static readonly byte[] _scan = [255, 218];
    private static readonly byte[] _end = [255, 217];
    private static readonly byte[] _png = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] _jpeg = [255, 216, 255];
}
