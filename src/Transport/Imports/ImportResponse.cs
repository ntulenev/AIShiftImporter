using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Transport;

/// <summary>History row with empty detail arrays for compatibility.</summary>
/// <param name="Id">Polling identifier.</param>
/// <param name="Name">Original file name.</param>
/// <param name="CreatedAt">Submission time.</param>
/// <param name="UpdatedAt">Last persisted change.</param>
/// <param name="Stage">Processing stage.</param>
/// <param name="Method">Processing method code.</param>
/// <param name="Count">Published shift count.</param>
/// <param name="Issue">Reason for review or failure.</param>
/// <param name="Rows">Submitted or published shifts.</param>
/// <param name="Trace">Processing observations.</param>
/// <param name="Status">Public polling status.</param>
/// <param name="Pending">Whether manual review is available.</param>
public record ImportResponse(Guid Id, string Name, DateTime CreatedAt, DateTime UpdatedAt,
    string Stage, string Method, int Count, string? Issue, ImmutableArray<DraftResponse> Rows,
    ImmutableArray<EvidenceResponse> Trace, string Status, bool Pending)
{
    /// <summary>Projects the summary without carrying over the original draft or audit trail.</summary>
    /// <param name="import">Persisted import snapshot.</param>
    public static ImportResponse From(Import import)
    {
        ArgumentNullException.ThrowIfNull(import);
        var status = import.Stage switch
        {
            Models.Stage.Processing => ImportAcceptedResponse.IN_PROGRESS,
            Models.Stage.Imported => "ok",
            _ => "failed"
        };
        return new(import.Id, import.Name, import.CreatedAt, import.UpdatedAt, import.Stage.ToString(),
            import.Method.Code, import.Count, import.Issue, [], [], status, import.Stage == Models.Stage.Pending);
    }
}
