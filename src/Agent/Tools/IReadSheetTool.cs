using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Reads one named worksheet and returns its contents to the session.</summary>
public interface IReadSheetTool
{
    /// <summary>Reads the requested worksheet and records the result.</summary>
    /// <param name="command">Typed request from the model.</param>
    /// <param name="label">Operation name for the timeline.</param>
    /// <param name="context">State of this extraction attempt.</param>
    /// <param name="reply">Reply channel for worksheet data.</param>
    void Execute(ReadSheet command, string label, RosterToolContext context, ISheetReply reply);
}
