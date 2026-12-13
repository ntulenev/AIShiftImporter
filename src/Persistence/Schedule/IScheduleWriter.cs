using AIShiftImporter.Models;
using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Atomically checks existing assignments and inserts a complete roster.</summary>
public interface IScheduleWriter
{
    /// <summary>Serializes overlap checks and insertion on the publisher's connection.</summary>
    /// <param name="db">Connection holding the publication transaction.</param>
    /// <param name="roster">Validated shifts from one import.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task<ScheduleWriteResult> InsertAsync(NpgsqlConnection db, Roster roster, CancellationToken ct);
}
