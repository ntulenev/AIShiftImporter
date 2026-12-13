using AIShiftImporter.Agent;
using AIShiftImporter.OpenAI;
using AIShiftImporter.Persistence;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Hosting;

/// <summary>Registers typed options, storage and the durable worker.</summary>
internal static class Composition
{
    internal static void AddImporter(this WebApplicationBuilder builder)
    {
        AddImporterOptions(builder);
        builder.Services.AddPersistence();
        builder.Services.AddDocumentReaders();
        builder.Services.AddOpenAi();
        builder.Services.AddRosterAgent();
        builder.Services.AddImportProcessing();
        builder.Services.AddHttpTransport();
    }

    private static void AddImporterOptions(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddOptions<DatabaseOptions>().BindConfiguration(DATABASE)
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionString), "Configure Database connection.")
            .ValidateOnStart();
        var settings = builder.Configuration.GetSection(AGENT);
        var key = builder.Configuration[API_KEY];
        services.AddOptions<AgentOptions>().Bind(settings)
            .Validate(o => o.MaxInputTokens > 0 && o.MaxOutputTokens > 0 && o.MaxTotalTokens > 0,
                "Configure positive Agent token limits.")
            .Configure(o => o.ApiKey = key ?? string.Empty)
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.Model) && o.MaxTurns is >= 1 and <= MAX_TURNS,
                $"Configure Agent model and a turn limit between 1 and {MAX_TURNS}.")
            .ValidateOnStart();
        services.AddSingleton<IOptions<AgentLoopOptions>>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
            return Options.Create(new AgentLoopOptions(options.Model, options.MaxTurns, options.RunDescription));
        });
    }

    private const int MAX_TURNS = 8;
    private const string AGENT = "Agent";
    private const string API_KEY = "OPENAI_API_KEY";
    private const string DATABASE = "Database";
}
