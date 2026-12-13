using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Worker result tied to one processing attempt.</summary>
/// <param name="id">Target import.</param>
/// <param name="attempt">Claimed processing attempt.</param>
/// <param name="proposal">Submitted result.</param>
/// <param name="trace">Immutable history for this decision.</param>
internal sealed class WorkerCompletion(Guid id, AttemptNumber attempt, Proposal proposal,
    ImmutableArray<Evidence> trace) : RosterSubmission(id, proposal, trace)
{
    /// <inheritdoc />
    public override bool CanApply(Stage stage, AttemptNumber? current) =>
        stage == Stage.Processing && current == attempt;
}
