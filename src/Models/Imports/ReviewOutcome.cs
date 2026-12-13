namespace AIShiftImporter.Models;

/// <summary>Distinguishes invalid input from a conflict with current state.</summary>
public enum ReviewOutcome
{
    /// <summary>The operator decision was saved.</summary>
    Committed,

    /// <summary>The submitted corrections failed validation.</summary>
    Invalid,

    /// <summary>The database state prevented publication.</summary>
    Conflict
}
