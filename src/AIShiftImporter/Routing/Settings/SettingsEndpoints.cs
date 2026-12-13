using AIShiftImporter.OpenAI;
using AIShiftImporter.Transport;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Routing;

/// <summary>Exposes only the agent availability flag to the portal.</summary>
internal static class SettingsEndpoints
{
    internal static void MapSettings(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/settings", (IOptions<AgentOptions> options) =>
            new SettingsResponse(options.Value.IsAvailable));
}
