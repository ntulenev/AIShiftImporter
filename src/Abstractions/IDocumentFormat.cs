using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Recognizes and decodes one family of partner documents.</summary>
public interface IDocumentFormat
{
    /// <summary>Returns null for an unsupported format. Invalid recognized files stop processing.</summary>
    /// <param name="file">Original schedule.</param>
    /// <param name="trace">Evidence for this attempt.</param>
    /// <param name="ct">Processing deadline.</param>
    RosterDocument? TryOpen(Upload file, ProcessingTrace trace, CancellationToken ct);
}
