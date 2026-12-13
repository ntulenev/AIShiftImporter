using System.Text;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Logic;

/// <summary>Routes the exact partner contract to C# and unfamiliar documents to the agent.</summary>
public sealed class RosterReader : IRosterReader
{
    /// <summary>Uses the agent only for unknown formats.</summary>
    /// <param name="agent">Reader for nonstandard files.</param>
    public RosterReader(IRosterAgent agent)
    {
        ArgumentNullException.ThrowIfNull(agent);
        _agent = agent;
    }

    /// <inheritdoc />
    public Task<Proposal> ReadAsync(IProcessingAttempt job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        ct.ThrowIfCancellationRequested();
        var file = job.File;
        if (file.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            using var input = new StreamReader(file.OpenRead(), _utf8);
            if (input.ReadLine()?.Trim() == HEADER)
            {
                job.Trace.Append(new("CSV · C#", "Recognized the CSV header. Each date marks the start of a shift."));
                return Task.FromResult(Parse(input, ct));
            }
        }

        job.Trace.Append(new("Reader selection", "The file does not match the standard CSV format."));
        return _agent.ExtractAsync(job, ct);
    }

    private static Proposal Parse(StreamReader input, CancellationToken ct)
    {
        List<Draft> rows = [];
        int lineNumber = 1;
        while (input.ReadLine() is { } line)
        {
            ct.ThrowIfCancellationRequested();
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (rows.Count == Roster.MAX_ROWS)
            {
                return Proposal.Review(ImportMethod.Csv,
                    $"Split the file into batches of up to {Roster.MAX_ROWS} shifts.");
            }

            var cells = line.Split(DELIMITER, FIELD_COUNT + 1, StringSplitOptions.TrimEntries);
            if (line.Contains(char.MinValue) || cells.Length != FIELD_COUNT)
            {
                // A prefix would look like a complete proposal in the approval form.
                return Proposal.Review(ImportMethod.Csv,
                    $"Check CSV structure at line {lineNumber}. Enter the full schedule.");
            }

            rows.Add(new(cells[0], cells[1], cells[START], cells[END]));
        }

        return Proposal.FromCsv(rows);
    }

    private const string HEADER = "employee_id,shift_date,start_time,end_time";
    private const char DELIMITER = ',';
    private const int FIELD_COUNT = 4;
    private const int START = 2;
    private const int END = 3;
    private static readonly UTF8Encoding _utf8 = new(false, true);
    private readonly IRosterAgent _agent;
}
