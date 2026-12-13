namespace AIShiftImporter.Models;

/// <summary>Processing states, including separate outcomes for review and technical failure.</summary>
public enum Stage
{
    /// <summary>Waiting for or leased by a worker.</summary>
    Processing,
    /// <summary>All shifts are committed.</summary>
    Imported,
    /// <summary>An operator can supply corrections.</summary>
    Pending,
    /// <summary>The worker could not complete the run.</summary>
    Failed,
    /// <summary>An operator dismissed the file.</summary>
    Rejected
}
