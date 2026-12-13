using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Opens a bounded document for evidence-based extraction.</summary>
public interface IRosterDocumentReader
{
    /// <summary>Reads the original schedule and records the source available for inspection.</summary>
    /// <param name="file">Original schedule.</param>
    /// <param name="trace">Processing history.</param>
    /// <param name="ct">Processing deadline.</param>
    RosterDocument Open(Upload file, ProcessingTrace trace, CancellationToken ct);
}
