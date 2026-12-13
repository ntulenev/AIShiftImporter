using System.Text;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Logic;

/// <summary>Reads complete UTF-8 notes and nonstandard CSV schedules.</summary>
public sealed class TextFormat : IDocumentFormat
{
    /// <inheritdoc />
    public RosterDocument? TryOpen(Upload file, ProcessingTrace trace, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(trace);
        ct.ThrowIfCancellationRequested();
        if (Path.GetExtension(file.Name).ToLowerInvariant() is not (".txt" or ".csv"))
        {
            return null;
        }

        var text = _utf8.GetString(file.Content);
        if (text.Length > MAX_CHARS || text.Contains(char.MinValue))
        {
            throw new InvalidDataException("The schedule exceeds the text limit or contains null characters.");
        }

        trace.Append(new("read_file", $"Read the full text · {text.Length} characters"));
        return new(text);
    }

    private const int MAX_CHARS = 16000;
    private static readonly UTF8Encoding _utf8 = new(false, true);
}
