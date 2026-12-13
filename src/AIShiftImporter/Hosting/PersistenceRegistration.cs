using AIShiftImporter.Abstractions;
using AIShiftImporter.Persistence;

namespace AIShiftImporter.Hosting;

/// <summary>Registers persistence dependencies.</summary>
internal static class PersistenceRegistration
{
    internal static void AddPersistence(this IServiceCollection services)
    {
        services.AddSingleton<IPostgresPool, PostgresPool>();
        services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();
        services.AddSingleton<IModelRunGuard, ModelRunGuard>();
        services.AddSingleton<IImportInbox, ImportQueue>();
        services.AddSingleton<IJobClaimer>(sp =>
            (IJobClaimer)sp.GetRequiredService<IImportInbox>());
        services.AddSingleton<ISourceRetention, SourceRetention>();
        services.AddHostedService<RetentionWorker>();
        services.AddSingleton<IImportHistory, ImportHistory>();
        services.AddSingleton<IImportDetails>(sp =>
            (IImportDetails)sp.GetRequiredService<IImportHistory>());
        services.AddSingleton<IImportSource>(sp =>
            (IImportSource)sp.GetRequiredService<IImportHistory>());
        services.AddSingleton<IScheduleReader, ScheduleReader>();
        services.AddSingleton<IImportChanges, ImportChanges>();
        services.AddSingleton<IScheduleWriter, ScheduleWriter>();
        services.AddSingleton<IPublicationTransactions, PublicationTransactions>();
        services.AddSingleton<IImportPublisher, ImportPublisher>();
        services.AddSingleton<IEmployeeDirectory, PostgresDirectory>();
        services.AddSingleton<ICalendarDirectory>(sp =>
            (ICalendarDirectory)sp.GetRequiredService<IEmployeeDirectory>());
        services.AddSingleton<IPublicationDirectory>(sp =>
            (IPublicationDirectory)sp.GetRequiredService<IEmployeeDirectory>());
        services.AddSingleton<ITokenLedger, TokenLedger>();
        services.AddSingleton<IBillingReports, BillingReports>();
    }
}
