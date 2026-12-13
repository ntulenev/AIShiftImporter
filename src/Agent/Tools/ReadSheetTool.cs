using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Reads one named worksheet and returns its contents to the session.</summary>
public sealed class ReadSheetTool : IReadSheetTool
{
    /// <inheritdoc />
    public void Execute(ReadSheet command, string label, RosterToolContext context, ISheetReply reply)
    {
        var worksheet = context.Source.ReadSheet(command.Name);
        var detail = worksheet is null ? "unknown sheet" : $"{worksheet.Rows.Length} rows";
        context.History.Append(new(label, $"{command.Name} · {detail}"));
        reply.ReportSheet(worksheet);
    }
}
