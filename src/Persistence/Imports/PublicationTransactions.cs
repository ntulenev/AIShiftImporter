using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Runs each publication in its own PostgreSQL transaction.</summary>
public sealed class PublicationTransactions : IPublicationTransactions
{
    /// <summary>Uses the shared application pool.</summary>
    /// <param name="pool">Source of publication connections.</param>
    public PublicationTransactions(IPostgresPool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        _pool = pool;
    }

    /// <inheritdoc />
    public async Task<PublicationResult> ExecuteAsync(Func<IPublicationCommands, Task<PublicationResult>> publish,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(publish);
        await using var db = await _pool.OpenConnectionAsync(ct);
        await using var transaction = await db.BeginTransactionAsync(ct);
        var result = await publish(new PublicationCommands(transaction));
        if (result.Succeeded)
        {
            ct.ThrowIfCancellationRequested();
            await transaction.CommitAsync(ct);
        }

        return result;
    }

    private readonly IPostgresPool _pool;
}
