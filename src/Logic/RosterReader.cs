using System.Text;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Logic;

/// <summary>Routes the exact partner contract to C# and unfamiliar documents to the agent.</summary>
public sealed class RosterReader
{
    /// <summary>Uses the agent only for unknown formats.</summary>
    /// <param name="agent">Reader for nonstandard files.</param>
    public RosterReader(IRosterAgent agent)
    {
        ArgumentNullException.ThrowIfNull(agent);
        _agent = agent;
    }

    /// <summary>Extracts proposals without writing to the calendar.</summary>
    /// <param name="file">Partner report.</param>
    /// <param name="trace">Evidence for the history view.</param>
    /// <param name="ct">Cancellation signal.</param>
    public Task<Proposal> ReadAsync(Upload file, List<Evidence> trace, CancellationToken ct)
    {
        if (file.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            using var input = new StreamReader(new MemoryStream(file.Content), _utf8);
            if (input.ReadLine()?.Trim() == HEADER)
            {
                trace.Add(new("CSV · C#", "Recognized the CSV header. Each date marks the start of a shift."));
                return Task.FromResult(Parse(input));
            }
        }

        trace.Add(new("Reader selection", "Sent the unfamiliar format to the agent."));
        return _agent.ExtractAsync(file, trace, ct);
    }

    private static Proposal Parse(StreamReader input)
    {
        List<Draft> rows = [];
        while (input.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var cells = line.Split(DELIMITER, StringSplitOptions.TrimEntries);
            if (line.Contains(char.MinValue) || cells.Length != FIELD_COUNT || rows.Count == Roster.MAX_ROWS)
            {
                return new(METHOD, [.. rows], $"Check CSV structure at line {rows.Count + HEADER_OFFSET}.");
            }

            var (employee, date, start, end) = (cells[0], cells[1], cells[START], cells[END]);
            rows.Add(new(employee, date, start, end));
        }

        return new(METHOD, [.. rows]);
    }

    private const string METHOD = "csv";
    private const string HEADER = "employee_id,shift_date,start_time,end_time";
    private const char DELIMITER = ',';
    private const int FIELD_COUNT = 4;
    private const int HEADER_OFFSET = 2;
    private const int START = 2;
    private const int END = 3;
    private static readonly UTF8Encoding _utf8 = new(false, true);
    private readonly IRosterAgent _agent;
}
