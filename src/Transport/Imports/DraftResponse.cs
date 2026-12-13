namespace AIShiftImporter.Transport;

/// <summary>Unverified values displayed in the correction form.</summary>
/// <param name="EmployeeId">Original employee number.</param>
/// <param name="Date">Local shift date.</param>
/// <param name="Start">Start time.</param>
/// <param name="End">End time.</param>
public sealed record DraftResponse(string EmployeeId, string Date, string Start, string End);
