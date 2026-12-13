namespace AIShiftImporter.Models;

/// <summary>Origin and requested action of an import decision.</summary>
internal enum DecisionKind
{
    /// <summary>A worker finished its lease.</summary>
    Completion,
    /// <summary>An operator submitted a replacement roster.</summary>
    Approval,
    /// <summary>An operator dismissed the file.</summary>
    Rejection
}
