using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Checks the proposed shifts against the original file and verified employee numbers.</summary>
public interface ISubmitRosterTool
{
    /// <summary>Concludes the attempt with a proposal for the service to validate.</summary>
    /// <param name="command">Typed request from the model.</param>
    /// <param name="context">State of this extraction attempt.</param>
    Proposal Execute(SubmitRoster command, RosterToolContext context);
}
