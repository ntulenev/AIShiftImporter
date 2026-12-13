using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Recognizes a partner contract and parses it without model inference.</summary>
public interface IStructuredRosterParser
{
    /// <summary>Returns null only for an unrecognized format. Invalid recognized files require manual review.</summary>
    /// <param name="file">Original schedule.</param>
    /// <param name="trace">History of the current attempt.</param>
    /// <param name="ct">Processing deadline.</param>
    Proposal? TryParse(Upload file, ProcessingTrace trace, CancellationToken ct);
}
