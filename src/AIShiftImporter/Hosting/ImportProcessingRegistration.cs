using AIShiftImporter.Abstractions;
using AIShiftImporter.Logic;

namespace AIShiftImporter.Hosting;

/// <summary>Registers import processing dependencies.</summary>
internal static class ImportProcessingRegistration
{
    internal static void AddImportProcessing(this IServiceCollection services)
    {
        services.AddScoped<IRosterReader, RosterReader>();
        services.AddSingleton<IPollDelay, WorkerClock>();
        services.AddSingleton<IProcessingTimeout>(sp =>
            (IProcessingTimeout)sp.GetRequiredService<IPollDelay>());
        services.AddScoped<IImportReviewService, ImportReviewService>();
        services.AddScoped<IImportProcessor, ImportProcessor>();
        services.AddHostedService<ImportWorker>();
    }
}
