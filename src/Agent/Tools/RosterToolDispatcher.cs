using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Dispatches typed model requests to the available roster tools.</summary>
public sealed class RosterToolDispatcher : IRosterToolDispatcher
{
    /// <summary>Creates the tool dispatcher.</summary>
    /// <param name="sheets">Worksheet reader.</param>
    /// <param name="employees">Personnel lookup.</param>
    /// <param name="submission">Final proposal checks.</param>
    public RosterToolDispatcher(IReadSheetTool sheets,
        ILookupEmployeesTool employees,
        ISubmitRosterTool submission)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(employees);
        ArgumentNullException.ThrowIfNull(submission);
        _sheets = sheets;
        _employees = employees;
        _submission = submission;
    }

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ModelStep step, RosterToolContext context, IToolReplies session,
        CancellationToken ct)
    {
        switch (step.Action)
        {
            case ReadSheet sheet when context.Source.IsWorkbook:
                _sheets.Execute(sheet, step.Label, context, session);
                return ToolResult.Continue;
            case LookupEmployees lookup:
                await _employees.ExecuteAsync(lookup, step.Label, context, session, ct);
                return ToolResult.Continue;
            case SubmitRoster submission:
                return ToolResult.Finish(_submission.Execute(submission, context));
            case RequestReview review:
                return ToolResult.Finish(Proposal.Review(ImportMethod.Agent, review.Reason));
            default:
                return ToolResult.Finish(Proposal.Review(ImportMethod.Agent, "Unexpected tool for this document."));
        }
    }

    private readonly IReadSheetTool _sheets;
    private readonly ILookupEmployeesTool _employees;
    private readonly ISubmitRosterTool _submission;
}
