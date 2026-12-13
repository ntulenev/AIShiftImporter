using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Projects publication facts onto the existing stored timeline format.</summary>
public static class ImportHistoryFormatter
{
    /// <summary>Formats the steps appended by a committable transition.</summary>
    /// <param name="change">Result of validation and conflict detection.</param>
    public static ImmutableArray<Evidence> Format(ImportTransition change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var trace = change.CommittedTrace();
        if (change.Directory is { } check)
        {
            trace = trace.Add(new("PostgreSQL directory", $"Matched {check.Matched} of {check.Requested} employees."));
        }

        string outcome = change.Stage switch
        {
            Stage.Rejected => "The operator rejected the file.",
            Stage.Imported => change.Count == 1 ? "Published one shift." : $"Published {change.Count} shifts.",
            _ => change.Issue ?? throw new InvalidOperationException("Missing publication issue.")
        };
        return trace.Add(new(change.Stage.ToString(), outcome));
    }
}
