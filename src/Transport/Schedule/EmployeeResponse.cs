namespace AIShiftImporter.Transport;

/// <summary>Staff directory entry for the weekly schedule.</summary>
/// <param name="Id">Personnel number.</param>
/// <param name="Name">Display name.</param>
/// <param name="Team">Team name.</param>
public sealed record EmployeeResponse(string Id, string Name, string Team);
