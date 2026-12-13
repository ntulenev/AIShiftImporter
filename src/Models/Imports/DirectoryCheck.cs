namespace AIShiftImporter.Models;

/// <summary>Directory coverage observed while validating a proposed schedule.</summary>
/// <param name="Requested">Distinct personnel numbers submitted for verification.</param>
/// <param name="Matched">Personnel numbers returned by the directory.</param>
public sealed record DirectoryCheck(int Requested, int Matched);
