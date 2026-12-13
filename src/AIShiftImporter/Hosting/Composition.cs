using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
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
        services.AddSingleton<TokenLedger>();
        services.AddSingleton<ITokenLedger>(sp => sp.GetRequiredService<TokenLedger>());
        services.AddSingleton<IEmployeeDirectory>(sp => sp.GetRequiredService<ImportStore>());
        var settings = builder.Configuration.GetSection(AGENT);
        var key = builder.Configuration[API_KEY];
        services.AddOptions<AgentOptions>().Bind(settings)
            .Configure(o => o.ApiKey = key ?? string.Empty)
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.Model) && o.MaxTurns is >= 1 and <= MAX_TURNS,
                $"Configure Agent model and a turn limit between 1 and {MAX_TURNS}.")
            .ValidateOnStart();
        services.AddHttpClient<RosterAgent>();
        services.AddSingleton<IRosterAgent>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
            return options.Enabled && !string.IsNullOrWhiteSpace(options.ApiKey)
                ? sp.GetRequiredService<RosterAgent>() : new ManualFallback();
        });
        services.AddSingleton<RosterReader>();
        services.AddHostedService<ImportWorker>();
    }

    private const int MAX_TURNS = 8;
    private const string AGENT = "Agent";
    private const string API_KEY = "OPENAI_API_KEY";
    private const string DATABASE = "Database";
}

/// <summary>Connection settings bound once at startup.</summary>
internal sealed class DatabaseOptions
{
    /// <summary>Gets the PostgreSQL data source settings.</summary>
    public string ConnectionString { get; init; } = string.Empty;
}
