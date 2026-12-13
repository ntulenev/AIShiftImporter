using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Records a completed call independently of the import deadline.</summary>
public interface IModelUsageRecorder
{
    /// <summary>Charges the completed step and appends the reported usage.</summary>
    /// <param name="job">Current attempt and timeline.</param>
    /// <param name="turn">Step number within the attempt.</param>
    /// <param name="step">Completed model response.</param>
    Task RecordAsync(IProcessingAttempt job, TurnNumber turn, ModelStep step);
}
