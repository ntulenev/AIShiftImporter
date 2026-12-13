using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Checks the proposed shifts against the original file and verified employee numbers.</summary>
public sealed class SubmitRosterTool : ISubmitRosterTool
{
    /// <inheritdoc />
    public Proposal Execute(SubmitRoster command, RosterToolContext context)
    {
        context.History.Append(new("Source evidence", command.Evidence));
        return context.Evidence.Submit(command.Rows, context.Source.PersonnelNumbers(), context.Source.Complete,
            command.Evidence, command.Issue);
    }
}
