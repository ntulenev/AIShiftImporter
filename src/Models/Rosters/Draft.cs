namespace AIShiftImporter.Models;

/// <summary>Raw shift values retained for review, including incomplete or invalid data.</summary>
/// <param name="EmployeeId">Personnel number.</param>
/// <param name="Date">Local start date.</param>
/// <param name="Start">Local start time.</param>
/// <param name="End">Local end time, possibly on the next day.</param>
public sealed record Draft(string EmployeeId, string Date, string Start, string End);
