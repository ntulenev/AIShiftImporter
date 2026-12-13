using AIShiftImporter.Abstractions;
using AIShiftImporter.Documents;
using AIShiftImporter.Logic;

namespace AIShiftImporter.Hosting;

/// <summary>Registers document readers dependencies.</summary>
internal static class DocumentReadersRegistration
{
    internal static void AddDocumentReaders(this IServiceCollection services)
    {
        services.AddSingleton<IStructuredRosterParser, CsvRosterParser>();
        services.AddSingleton<IDocumentFormat, WorkbookFormat>();
        services.AddSingleton<IDocumentFormat, ImageFormat>();
        services.AddSingleton<IDocumentFormat, TextFormat>();
        services.AddSingleton<IRosterDocumentReader, RosterDocumentReader>();
    }
}
