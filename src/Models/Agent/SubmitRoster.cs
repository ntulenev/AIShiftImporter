using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Submits the model's interpretation of the supplied schedule.</summary>
/// <param name="Rows">All draft assignments.</param>
/// <param name="Evidence">Source references for the proposed shifts.</param>
/// <param name="Issue">Ambiguity reported by the model.</param>
/// <param name="Proofs">Source coordinates in the same order as the draft rows.</param>
public sealed record SubmitRoster(ImmutableArray<Draft> Rows, string Evidence, string? Issue,
    ImmutableArray<ShiftEvidence?> Proofs = default) : RosterAction
{
    /// <summary>Reduces dated times only if the shift date and overnight convention confirm them.</summary>
    public SubmitRoster NormalizeLocalTimes() =>
        this with { Rows = [.. Rows.Select(Shift.NormalizeLocalTimes)] };
}
