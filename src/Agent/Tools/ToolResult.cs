using System.Diagnostics.CodeAnalysis;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Indicates whether the agent should request another step or return a proposal.</summary>
public sealed class ToolResult
{
    private ToolResult(Proposal? proposal) => Proposal = proposal;

    /// <summary>Ends the conversation with a proposal.</summary>
    /// <param name="proposal">Completed proposal or request for review.</param>
    public static ToolResult Finish(Proposal proposal) =>
        new(proposal ?? throw new ArgumentNullException(nameof(proposal)));

    /// <summary>Gets the result after returning data to the model.</summary>
    public static ToolResult Continue { get; } = new(null);

    /// <summary>Gets whether the agent has reached a final decision.</summary>
    [MemberNotNullWhen(true, nameof(Proposal))]
    public bool Finished => Proposal is not null;

    /// <summary>Gets the final proposal for a completed run.</summary>
    public Proposal? Proposal { get; }
}
