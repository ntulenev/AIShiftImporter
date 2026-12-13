using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Routes each partner file to the appropriate reader.</summary>
public interface IRosterReader
{
    /// <summary>Extracts proposals without writing to the calendar.</summary>
    /// <param name="job">Claimed report and attempt number.</param>
    /// <param name="trace">Evidence for the history view.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task<Proposal> ReadAsync(Job job, List<Evidence> trace, CancellationToken ct);
}
