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

/// <summary>Original upload retained for review.</summary>
/// <param name="Name">Base file name.</param>
/// <param name="Content">Unmodified attachment.</param>
public sealed record Upload(string Name, byte[] Content);

/// <summary>Work claimed exclusively for one processing attempt.</summary>
/// <param name="Id">Job identifier.</param>
/// <param name="Attempt">Fencing number for stale workers.</param>
/// <param name="File">Original schedule.</param>
public sealed record Job(Guid Id, int Attempt, Upload File);

/// <summary>Observable evidence produced by the pipeline.</summary>
/// <param name="Action">Reader, tool or decision.</param>
/// <param name="Detail">Operator-facing result.</param>
public sealed record Evidence(string Action, string Detail);

/// <summary>Current state and audit trail for an upload.</summary>
/// <param name="Id">Job identifier.</param>
/// <param name="Name">File name.</param>
/// <param name="CreatedAt">Acceptance time.</param>
/// <param name="UpdatedAt">Most recent change.</param>
/// <param name="Stage">Current stage.</param>
/// <param name="Method">Processing method.</param>
/// <param name="Count">Number of committed shifts.</param>
/// <param name="Issue">Actionable review or failure reason.</param>
/// <param name="Rows">Proposed or accepted data in the detail view.</param>
/// <param name="Trace">Decision history in the detail view.</param>
public sealed record Import(Guid Id, string Name, DateTime CreatedAt, DateTime UpdatedAt, Stage Stage,
    string Method, int Count, string? Issue, Draft[] Rows, Evidence[] Trace)
{
    /// <summary>Gets the three-state external polling contract.</summary>
    public string Status => Stage switch
    {
        Stage.Processing => IN_PROGRESS,
        Stage.Imported => "ok",
        _ => "failed"
    };

    /// <summary>Gets whether the operator can still resolve the job.</summary>
    public bool Pending => Stage == Stage.Pending;

    /// <summary>Polling status for both newly accepted and leased imports.</summary>
    public const string IN_PROGRESS = "in_progress";
}

/// <summary>Reader proposal awaiting transactional verification.</summary>
/// <param name="Method">Source of the proposal.</param>
/// <param name="Rows">All detected shifts including incomplete ones.</param>
/// <param name="Issue">A blocking ambiguity, if any.</param>
/// <param name="Failed">Indicates technical failure.</param>
public sealed record Proposal(string Method, Draft[] Rows, string? Issue = null, bool Failed = false);
