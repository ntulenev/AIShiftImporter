using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Read-only projection of an import for HTTP polling, history and review.</summary>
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
    string Method, int Count, string? Issue, ImmutableArray<Draft> Rows, ImmutableArray<Evidence> Trace)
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
