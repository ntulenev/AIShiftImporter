namespace AIShiftImporter.Hosting;

/// <summary>Connection settings bound once at startup.</summary>
internal sealed class DatabaseOptions
{
    /// <summary>Gets the PostgreSQL data source settings.</summary>
    public string ConnectionString { get; init; } = string.Empty;
}
