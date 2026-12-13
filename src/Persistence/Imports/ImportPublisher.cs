using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Coordinates one transaction for validation, shift publication and import history.</summary>
public sealed class ImportPublisher : IImportPublisher
{
    /// <summary>Uses the same connection for the entire publication decision.</summary>
    /// <param name="pool">PostgreSQL connection pool.</param>
    /// <param name="imports">Row locks and import updates.</param>
    /// <param name="directory">Directory entries verified under the publication lock.</param>
    /// <param name="schedule">Calendar overlap check and batch insertion.</param>
    public ImportPublisher(IPostgresPool pool, IImportChanges imports, IPublicationDirectory directory,
        IScheduleWriter schedule)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(imports);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(schedule);
        _pool = pool;
        _imports = imports;
        _directory = directory;
        _schedule = schedule;
    }

    /// <inheritdoc />
    public async Task<PublicationResult> FinishAsync(ImportDecision decision, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);
        await using var db = await _pool.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        var current = await _imports.LockAsync(db, decision.Id, ct);
        if (current is null)
        {
            return PublicationResult.Conflict("Import missing or already resolved.");
        }

        var ids = decision.RequestedEmployees;
        var staff = ids.IsEmpty ? [] : await _directory.LockMatchesAsync(db, ids, ct);
        var plan = ImportTransition.Plan(decision, current.Stage, current.Attempt, staff);
        if (!plan.CanApply)
        {
            return PublicationResult.Conflict(plan.Issue);
        }

        var change = plan.Change;
        if (change.Schedule is { } roster)
        {
            var result = await _schedule.InsertAsync(db, roster, ct);
            if (result.HasOverlap)
            {
                change = change.BlockOverlap(result.Employee);
            }
        }

        if (change.IsConflict)
        {
            return PublicationResult.Conflict(change.Issue!);
        }

        await _imports.SaveAsync(db, decision.Id, change, ct);
        await tx.CommitAsync(ct);
        return PublicationResult.Committed;
    }

    private readonly IPostgresPool _pool;
    private readonly IImportChanges _imports;
    private readonly IPublicationDirectory _directory;
    private readonly IScheduleWriter _schedule;
}
