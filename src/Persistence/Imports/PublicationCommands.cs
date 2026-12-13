using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Binds every publication command to the same live transaction.</summary>
/// <param name="transaction">Active transaction for this publication.</param>
internal sealed class PublicationCommands(NpgsqlTransaction transaction) : IPublicationCommands
{
    /// <inheritdoc />
    public NpgsqlCommand CreateCommand()
    {
        var db = transaction.Connection ?? throw new InvalidOperationException("Publication has ended.");
        var command = db.CreateCommand();
        command.Transaction = transaction;
        return command;
    }
}
