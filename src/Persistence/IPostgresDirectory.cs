using System.Collections.Immutable;
using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Reads staff on the caller's connection so directory locks share the publication transaction.</summary>
public interface IPostgresDirectory
{
    /// <summary>Lists all employees for the calendar.</summary>
    /// <param name="db">Open calendar connection.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<ImmutableArray<Employee>> AllAsync(NpgsqlConnection db, CancellationToken ct);

    /// <summary>Locks exact directory matches for the duration of the publication transaction.</summary>
    /// <param name="db">Connection holding the import lock.</param>
    /// <param name="ids">Numbers from the proposed shifts.</param>
    /// <param name="ct">Request cancellation.</param>
    Task<ImmutableArray<Employee>> LockMatchesAsync(NpgsqlConnection db, IReadOnlyCollection<EmployeeNumber> ids,
        CancellationToken ct);
}
