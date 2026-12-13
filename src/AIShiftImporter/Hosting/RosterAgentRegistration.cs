using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.OpenAI;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Hosting;

/// <summary>Registers roster agent dependencies.</summary>
internal static class RosterAgentRegistration
{
    internal static void AddRosterAgent(this IServiceCollection services)
    {
        services.AddScoped<IRosterSessionFactory, RosterSessionFactory>();
        services.AddScoped<IModelUsageRecorder, ModelUsageRecorder>();
        services.AddScoped<IReadSheetTool, ReadSheetTool>();
        services.AddScoped<ILookupEmployeesTool, LookupEmployeesTool>();
        services.AddScoped<ISubmitRosterTool, SubmitRosterTool>();
        services.AddScoped<IRosterToolDispatcher, RosterToolDispatcher>();
        services.AddKeyedScoped<IRosterAgent, RosterAgent>(typeof(RosterAgent));
        services.AddScoped<IRosterAgent>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
            return options.IsAvailable ? sp.GetRequiredKeyedService<IRosterAgent>(typeof(RosterAgent)) : new ManualFallback();
        });
    }
}
