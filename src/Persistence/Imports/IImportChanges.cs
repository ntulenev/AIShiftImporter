using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Locks and updates an import on the publisher's transactional connection.</summary>
public interface IImportChanges
{
    /// <summary>Locks the import until commit or rollback.</summary>
    /// <param name="db">Connection holding the publication transaction.</param>
    /// <param name="id">Target import identifier.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task<LockedImport?> LockAsync(NpgsqlConnection db, Guid id, CancellationToken ct);

    /// <summary>Writes one validated transition and appends its evidence.</summary>
    /// <param name="db">Connection that locked this import.</param>
    /// <param name="id">Target import identifier.</param>
    /// <param name="change">Validated decision to persist.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task SaveAsync(NpgsqlConnection db, Guid id, ImportTransition change, CancellationToken ct);
}
