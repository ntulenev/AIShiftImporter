namespace AIShiftImporter.Transport;

/// <summary>Published shift in local time.</summary>
/// <param name="EmployeeId">Personnel number.</param>
/// <param name="Start">Inclusive shift start.</param>
/// <param name="End">Exclusive shift end.</param>
/// <param name="ImportId">Source import identifier.</param>
public sealed record ShiftResponse(string EmployeeId, DateTime Start, DateTime End, Guid ImportId);
