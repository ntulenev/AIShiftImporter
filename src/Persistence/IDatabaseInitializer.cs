namespace AIShiftImporter.Persistence;

/// <summary>Prepares the database before the host accepts imports.</summary>
public interface IDatabaseInitializer
{
    /// <summary>Applies pending schema migrations exactly once.</summary>
    /// <param name="ct">Startup cancellation.</param>
    Task InitializeAsync(CancellationToken ct);
}
