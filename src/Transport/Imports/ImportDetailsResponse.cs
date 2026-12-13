using System.Text.Json.Serialization;
using AIShiftImporter.Models;

namespace AIShiftImporter.Transport;

/// <summary>Detailed polling response with the shift rows and processing timeline.</summary>
public sealed record ImportDetailsResponse : ImportResponse
{
    /// <summary>Includes the draft and processing observations for a single import.</summary>
    /// <param name="import">Detailed projection from the import store.</param>
    public ImportDetailsResponse(Import import) : base(From(import))
    {
        SourceExpired = import.SourceExpired;
        Rows = [.. import.Rows.Select(row => new DraftResponse(row.EmployeeId, row.Date, row.Start, row.End))];
        Trace = [.. import.Trace.Select(item => new EvidenceResponse(item.Action, item.Detail))];
    }

    /// <summary>Gets the expiration flag only when the original has been removed.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceExpired { get; }
}
