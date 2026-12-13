using AIShiftImporter.Abstractions;
using AIShiftImporter.OpenAI;

namespace AIShiftImporter.Hosting;

/// <summary>Registers OpenAI dependencies.</summary>
internal static class OpenAiRegistration
{
    internal static void AddOpenAi(this IServiceCollection services)
    {
        services.AddHttpClient();
        services.AddSingleton<IResponseDecoder, ResponseDecoder>();
        services.AddScoped<IRosterModel, ResponsesModel>();
    }
}
