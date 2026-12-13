using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>A single conversation that accepts typed replies to the active model call.</summary>
public interface IRosterSession : ISheetReply, IEmployeeReply
{
    /// <summary>Requests a single processing step including reported token usage.</summary>
    /// <param name="ct">Processing deadline.</param>
    Task<ModelStep> NextAsync(CancellationToken ct);
}
