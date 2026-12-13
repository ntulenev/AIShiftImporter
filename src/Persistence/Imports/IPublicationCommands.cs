using Npgsql;

namespace AIShiftImporter.Persistence;

/// <summary>Provides commands bound to the active publication transaction.</summary>
public interface IPublicationCommands
{
    /// <summary>Creates a command on the connection holding the publication locks.</summary>
    NpgsqlCommand CreateCommand();
}
