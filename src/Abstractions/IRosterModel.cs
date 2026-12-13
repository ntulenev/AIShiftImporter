using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Starts an isolated model conversation for one input document.</summary>
public interface IRosterModel
{
    /// <summary>Starts with an entire plain-text schedule.</summary>
    /// <param name="text">Bounded text from the file.</param>
    IRosterSession FromText(string text);

    /// <summary>Starts with the worksheet index and enables sheet requests.</summary>
    /// <param name="names">Worksheet names in source order.</param>
    IRosterSession FromWorkbook(IEnumerable<string> names);

    /// <summary>Starts with a verified roster image.</summary>
    /// <param name="file">Read-only image supplied by the partner.</param>
    /// <param name="mediaType">Detected image format.</param>
    IRosterSession FromImage(Upload file, string mediaType);
}
