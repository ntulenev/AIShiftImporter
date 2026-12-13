using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Checks the proposed shifts against the original file and verified employee numbers.</summary>
public sealed class SubmitRosterTool : ISubmitRosterTool
{
    /// <inheritdoc />
    public Proposal Execute(SubmitRoster command, RosterToolContext context)
    {
        var original = command;
        command = context.Source.ResolveTextReferences(original.NormalizeLocalTimes());
        context.History.Append(new("Source evidence", command.Evidence));
        for (int i = 0; i < command.Rows.Length; i++)
        {
            if (command.Rows[i] != original.Rows[i])
            {
                var row = original.Rows[i];
                context.History.Append(new("Local times verified",
                    $"Row {i + 1} · {row.Start} to {row.End} agrees with the shift date and overnight rule."));
            }
        }

        if (!command.Proofs.IsDefault)
        {
            for (int i = 0; i < command.Proofs.Length; i++)
            {
                if (command.Proofs[i] is { Cells.IsDefault: false } proof)
                {
                    if (proof != original.Proofs[i])
                    {
                        context.History.Append(new("Source reference resolved",
                            $"Row {i + 1} · model line {original.Proofs[i]!.Line} · verified line {proof.Line}"));
                    }

                    var location = context.Source.Text is not null && proof.Line > 0 ? $"Line {proof.Line}"
                        : $"{proof.Sheet} {string.Join(", ", proof.Cells)}";
                    context.History.Append(new($"Row {i + 1}", $"{location} · {proof.SourceText}"));
                }
            }
        }

        return context.Evidence.Verify(command, context.Source);
    }
}
