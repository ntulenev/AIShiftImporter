using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Directory access within a publication transaction.</summary>
public interface IPublicationDirectory
{
    /// <summary>Locks exact directory matches for the duration of the publication transaction.</summary>
    /// <param name="db">Transaction holding the import lock.</param>
    /// <param name="ids">Numbers from the proposed shifts.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<ImmutableArray<Employee>> LockMatchesAsync(IPublicationCommands db,
        IReadOnlyCollection<EmployeeNumber> ids, CancellationToken ct);
}
