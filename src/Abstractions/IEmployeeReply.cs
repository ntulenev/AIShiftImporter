using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Directory tool response channel for the current model step.</summary>
public interface IEmployeeReply
{
    /// <summary>Returns only personnel numbers to the model.</summary>
    /// <param name="found">Confirmed numbers.</param>
    /// <param name="missing">Unresolved numbers.</param>
    void ReportEmployees(IEnumerable<EmployeeNumber> found, IEnumerable<EmployeeNumber> missing);
}
