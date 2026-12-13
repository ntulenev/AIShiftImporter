using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Dispatches typed model requests to the available roster tools.</summary>
public interface IRosterToolDispatcher
{
    /// <summary>Runs one command or ends the conversation when a tool is unavailable.</summary>
    /// <param name="step">Current model response.</param>
    /// <param name="context">State of this extraction attempt.</param>
    /// <param name="session">Conversation receiving the tool result.</param>
    /// <param name="ct">Attempt deadline.</param>
    Task<ToolResult> ExecuteAsync(ModelStep step, RosterToolContext context, IToolReplies session,
        CancellationToken ct);
}
