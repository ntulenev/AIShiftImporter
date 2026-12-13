namespace AIShiftImporter.Models;

/// <summary>Work claimed exclusively for one processing attempt.</summary>
/// <param name="Id">Job identifier.</param>
/// <param name="Attempt">Fencing number for stale workers.</param>
/// <param name="File">Original schedule.</param>
public sealed record Job(Guid Id, int Attempt, Upload File);
