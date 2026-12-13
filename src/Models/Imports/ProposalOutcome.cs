namespace AIShiftImporter.Models;

/// <summary>How the worker should handle a reader's result.</summary>
public enum ProposalOutcome
{
    /// <summary>The draft can be validated for publication.</summary>
    Candidate,
    /// <summary>An operator must resolve an issue first.</summary>
    Review,
    /// <summary>Technical failure without a usable draft.</summary>
    Failure
}
