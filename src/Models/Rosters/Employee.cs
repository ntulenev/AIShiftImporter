namespace AIShiftImporter.Models;

/// <summary>A staff record from the local directory.</summary>
/// <param name="Id">Personnel number in partner files.</param>
/// <param name="Name">Display name.</param>
/// <param name="Team">Department for filtering the calendar.</param>
public sealed record Employee(EmployeeNumber Id, string Name, string Team);
