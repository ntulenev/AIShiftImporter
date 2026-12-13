using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.Documents;
using AIShiftImporter.Logic;
using AIShiftImporter.OpenAI;
using AIShiftImporter.Persistence;
using AIShiftImporter.Routing;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Hosting;

/// <summary>Registers typed options, storage and the durable worker.</summary>
internal static class Composition
{
    internal static void AddImporter(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddProblemDetails();
        services.AddSingleton<IUploadReader, MultipartUploadReader>();
        services.AddOptions<DatabaseOptions>().BindConfiguration(DATABASE)
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionString), "Configure Database connection.")
            .ValidateOnStart();
        services.AddSingleton<IPostgresPool, PostgresPool>();
        services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();
        services.AddSingleton<IImportInbox, ImportQueue>();
        services.AddSingleton<IJobClaimer, ImportQueue>();
        services.AddSingleton<IImportHistory, ImportHistory>();
        services.AddSingleton<IImportDetails, ImportHistory>();
        services.AddSingleton<IImportSource, ImportHistory>();
        services.AddSingleton<IScheduleReader, ScheduleReader>();
        services.AddSingleton<IImportChanges, ImportChanges>();
        services.AddSingleton<IScheduleWriter, ScheduleWriter>();
        services.AddSingleton<IImportPublisher, ImportPublisher>();
        services.AddSingleton<IEmployeeDirectory, PostgresDirectory>();
        services.AddSingleton<ICalendarDirectory, PostgresDirectory>();
        services.AddSingleton<IPublicationDirectory, PostgresDirectory>();
        services.AddSingleton<ITokenLedger, TokenLedger>();
        services.AddSingleton<IBillingReports, BillingReports>();
        var settings = builder.Configuration.GetSection(AGENT);
        var key = builder.Configuration[API_KEY];
        services.AddOptions<AgentOptions>().Bind(settings)
            .Configure(o => o.ApiKey = key ?? string.Empty)
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.Model) && o.MaxTurns is >= 1 and <= MAX_TURNS,
                $"Configure Agent model and a turn limit between 1 and {MAX_TURNS}.")
            .ValidateOnStart();
        services.AddSingleton<IOptions<AgentLoopOptions>>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
            return Options.Create(new AgentLoopOptions(options.Model, options.MaxTurns));
        });
        services.AddSingleton<IStructuredRosterParser, CsvRosterParser>();
        services.AddSingleton<IDocumentFormat, WorkbookFormat>();
        services.AddSingleton<IDocumentFormat, ImageFormat>();
        services.AddSingleton<IDocumentFormat, TextFormat>();
        services.AddSingleton<IRosterDocumentReader, RosterDocumentReader>();
        services.AddHttpClient();
        services.AddSingleton<IResponseDecoder, ResponseDecoder>();
        services.AddScoped<IRosterModel, ResponsesModel>();
        services.AddScoped<IRosterSessionFactory, RosterSessionFactory>();
        services.AddScoped<IModelUsageRecorder, ModelUsageRecorder>();
        services.AddScoped<IReadSheetTool, ReadSheetTool>();
        services.AddScoped<ILookupEmployeesTool, LookupEmployeesTool>();
        services.AddScoped<ISubmitRosterTool, SubmitRosterTool>();
        services.AddScoped<IRosterToolDispatcher, RosterToolDispatcher>();
        services.AddKeyedScoped<IRosterAgent, RosterAgent>(AGENT);
        services.AddScoped<IRosterAgent>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
            return options.IsAvailable ? sp.GetRequiredKeyedService<IRosterAgent>(AGENT) : new ManualFallback();
        });
        services.AddScoped<IRosterReader, RosterReader>();
        services.AddSingleton<IPollDelay, WorkerClock>();
        services.AddSingleton<IProcessingTimeout, WorkerClock>();
        services.AddScoped<IImportProcessor, ImportProcessor>();
        services.AddHostedService<ImportWorker>();
    }

    private const int MAX_TURNS = 8;
    private const string AGENT = "Agent";
    private const string API_KEY = "OPENAI_API_KEY";
    private const string DATABASE = "Database";
}
