using AIShiftImporter.Abstractions;
using AIShiftImporter.Logic;
using AIShiftImporter.Persistence;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AIShiftImporter.Hosting;

/// <summary>Registers typed options, storage and the durable worker.</summary>
internal static class Composition
{
    internal static void AddImporter(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddProblemDetails();
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter<Models.Stage>()));
        services.AddOptions<DatabaseOptions>().BindConfiguration(DATABASE)
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionString), "Configure Database connection.")
            .ValidateOnStart();
        services.AddSingleton(sp =>
            NpgsqlDataSource.Create(sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));
        services.AddSingleton<ImportStore>();
        services.AddSingleton<IEmployeeDirectory>(sp => sp.GetRequiredService<ImportStore>());
        services.AddSingleton<IRosterAgent, ManualFallback>();
        services.AddSingleton<RosterReader>();
        services.AddHostedService<ImportWorker>();
    }

    private const string DATABASE = "Database";
}

/// <summary>Connection settings bound once at startup.</summary>
internal sealed class DatabaseOptions
{
    /// <summary>Gets the PostgreSQL data source settings.</summary>
    public string ConnectionString { get; init; } = string.Empty;
}
