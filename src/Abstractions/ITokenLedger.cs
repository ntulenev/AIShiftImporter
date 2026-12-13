using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Records model usage independently of the final publishing decision.</summary>
public interface ITokenLedger
{
    /// <summary>Appends one model turn, ignoring an already recorded attempt and turn.</summary>
    /// <param name="usage">Identity and counts of the model call.</param>
    /// <param name="ct">Persistence deadline.</param>
    Task RecordAsync(TokenUsage usage, CancellationToken ct);
}
