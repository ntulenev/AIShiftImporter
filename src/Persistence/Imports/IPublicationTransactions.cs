using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Owns the lifetime and commit decision of one publication transaction.</summary>
public interface IPublicationTransactions
{
    /// <summary>Commits successful publication and rolls back conflicts, cancellations and exceptions.</summary>
    /// <param name="publish">Operation sharing a single command context.</param>
    /// <param name="ct">Cancellation signal for opening and committing the transaction.</param>
    Task<PublicationResult> ExecuteAsync(Func<IPublicationCommands, Task<PublicationResult>> publish,
        CancellationToken ct);
}
