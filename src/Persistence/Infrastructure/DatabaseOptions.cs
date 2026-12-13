namespace AIShiftImporter.Persistence;

/// <summary>Connection settings bound once at startup.</summary>
public sealed class DatabaseOptions
{
    /// <summary>Gets the PostgreSQL data source settings.</summary>
    public string ConnectionString { get; set; } = string.Empty;
}
