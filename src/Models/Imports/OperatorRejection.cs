using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Dismissal that preserves stored draft rows.</summary>
/// <param name="id">Target import.</param>
/// <param name="trace">Immutable history for this decision.</param>
internal sealed class OperatorRejection(Guid id,
    ImmutableArray<Evidence> trace) : ImportDecision(id, trace);
