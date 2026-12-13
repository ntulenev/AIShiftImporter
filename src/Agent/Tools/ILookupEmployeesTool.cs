using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Checks requested employee numbers against the scoped directory.</summary>
public interface ILookupEmployeesTool
{
    /// <summary>Records verified and missing numbers and returns them to the session.</summary>
    /// <param name="command">Typed request from the model.</param>
    /// <param name="label">Operation name for the timeline.</param>
    /// <param name="context">State of this extraction attempt.</param>
    /// <param name="reply">Reply channel restricted to personnel numbers.</param>
    /// <param name="ct">Attempt deadline.</param>
    Task ExecuteAsync(LookupEmployees command, string label, RosterToolContext context,
        IEmployeeReply reply, CancellationToken ct);
}
