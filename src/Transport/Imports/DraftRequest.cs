using AIShiftImporter.Models;

namespace AIShiftImporter.Transport;

/// <summary>Shift values submitted by an operator.</summary>
/// <param name="EmployeeId">Employee number.</param>
/// <param name="Date">Local shift date.</param>
/// <param name="Start">Start time.</param>
/// <param name="End">End time.</param>
public sealed record DraftRequest(string EmployeeId, string Date, string Start, string End)
{
    /// <summary>Preserves the raw values for domain validation.</summary>
    public Draft ToDraft() => new(EmployeeId, Date, Start, End);
}
