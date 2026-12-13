using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Document and evidence owned by exactly one extraction attempt.</summary>
/// <param name="document">Opened partner file with worksheet read tracking.</param>
/// <param name="trace">Append-only history for the current attempt.</param>
public sealed class RosterToolContext(RosterDocument document, ProcessingTrace trace)
{
    /// <summary>Gets the source being inspected.</summary>
    public RosterDocument Source { get; } = document ?? throw new ArgumentNullException(nameof(document));

    /// <summary>Gets the current processing trace.</summary>
    public ProcessingTrace History { get; } = trace ?? throw new ArgumentNullException(nameof(trace));

    /// <summary>Gets the employee matches accumulated across tool calls.</summary>
    public RosterEvidence Evidence { get; } = new();
}
