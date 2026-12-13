using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Coordinates one transaction for validation, shift publication and import history.</summary>
public sealed class ImportPublisher : IImportPublisher
{
    /// <summary>Uses the same connection for the entire publication decision.</summary>
    /// <param name="transactions">Publication transaction boundary.</param>
    /// <param name="imports">Row locks and import updates.</param>
    /// <param name="directory">Directory entries verified under the publication lock.</param>
    /// <param name="schedule">Calendar overlap check and batch insertion.</param>
    public ImportPublisher(IPublicationTransactions transactions, IImportChanges imports, IPublicationDirectory directory,
        IScheduleWriter schedule)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        ArgumentNullException.ThrowIfNull(imports);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(schedule);
        _transactions = transactions;
        _imports = imports;
        _directory = directory;
        _schedule = schedule;
    }

    /// <inheritdoc />
    public async Task<PublicationResult> FinishAsync(ImportDecision decision, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);
        using var span = ImportTelemetry.Traces.StartActivity("import.publish");
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await _transactions.ExecuteAsync(db => PublishAsync(db, decision, ct), ct);
            }
            catch (Npgsql.NpgsqlException error) when (error.IsTransient && attempt < MAX_WRITES)
            {
                await Task.Delay(_backoff * attempt, ct);
            }
        }
    }

    private async Task<PublicationResult> PublishAsync(IPublicationCommands db, ImportDecision decision,
        CancellationToken ct)
    {
        var current = await _imports.LockAsync(db, decision.Id, ct);
        if (current is null)
        {
            return PublicationResult.Conflict("Import missing or already resolved.");
        }

        var ids = decision.RequestedEmployees;
        var staff = ids.IsEmpty ? [] : await _directory.LockMatchesAsync(db, ids, ct);
        TransitionPlan plan;
        using (ImportTelemetry.Traces.StartActivity("import.validate"))
        {
            plan = ImportTransition.Plan(decision, current.Stage, current.Attempt, staff);
        }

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

        if (change.IsConflict && change.Issue is { } issue)
        {
            return PublicationResult.Conflict(issue);
        }

        await _imports.SaveAsync(db, decision.Id, change, ct);
        return PublicationResult.Committed;
    }

    private const int MAX_WRITES = 3;
    private static readonly TimeSpan _backoff = TimeSpan.FromMilliseconds(100);
    private readonly IPublicationTransactions _transactions;
    private readonly IImportChanges _imports;
    private readonly IPublicationDirectory _directory;
    private readonly IScheduleWriter _schedule;
}
