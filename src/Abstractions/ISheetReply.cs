using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Workbook tool response channel for the current model step.</summary>
public interface ISheetReply
{
    /// <summary>Returns a requested sheet or indicates that the name was unknown.</summary>
    /// <param name="sheet">Requested sheet, or null for a missing sheet.</param>
    void ReportSheet(Worksheet? sheet);
}
