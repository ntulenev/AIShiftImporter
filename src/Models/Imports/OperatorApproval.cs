using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Manual proposal for a pending import.</summary>
/// <param name="id">Target import.</param>
/// <param name="proposal">Submitted result.</param>
/// <param name="trace">Immutable history for this decision.</param>
internal sealed class OperatorApproval(Guid id, Proposal proposal,
    ImmutableArray<Evidence> trace) : RosterSubmission(id, proposal, trace);
