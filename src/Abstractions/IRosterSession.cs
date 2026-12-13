using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>One attempt's model conversation with typed tool results.</summary>
public interface IRosterSession
{
    /// <summary>Requests a single processing step including reported token usage.</summary>
    /// <param name="ct">Processing deadline.</param>
    Task<ModelStep> NextAsync(CancellationToken ct);

    /// <summary>Returns a requested sheet or indicates that the name was unknown.</summary>
    /// <param name="sheet">Requested sheet, or null for a missing sheet.</param>
    void ReportSheet(Worksheet? sheet);

    /// <summary>Returns only personnel numbers to the model.</summary>
    /// <param name="found">Confirmed numbers.</param>
    /// <param name="missing">Unresolved numbers.</param>
    void ReportEmployees(IEnumerable<EmployeeNumber> found, IEnumerable<EmployeeNumber> missing);
}
