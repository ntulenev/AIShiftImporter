using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Paged history and pending queue projections.</summary>
public interface IImportHistory
{
    /// <summary>Reads a page of history or unresolved cases.</summary>
    /// <param name="pending">Restrict to pending jobs.</param>
    /// <param name="offset">Number of jobs to skip.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<ImmutableArray<Import>> ListAsync(bool pending, int offset, CancellationToken ct);
}
