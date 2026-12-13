using System.Text;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Documents;

/// <summary>Recognizes and parses the four-column partner CSV contract.</summary>
public sealed class CsvRosterParser : IStructuredRosterParser
{
    /// <inheritdoc />
    public Proposal? TryParse(Upload file, ProcessingTrace trace, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(trace);
        ct.ThrowIfCancellationRequested();
        if (!file.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            using var input = new StreamReader(file.OpenRead(), _utf8);
            if (input.ReadLine()?.Trim() != HEADER)
            {
                return null;
            }

            trace.Append(new("CSV · C#", "Recognized the CSV header. Each date marks the start of a shift."));
            return Parse(input, ct);
        }
        catch (DecoderFallbackException error)
        {
            throw new InvalidDataException("Invalid CSV encoding.", error);
        }
    }

    private static Proposal Parse(TextReader input, CancellationToken ct)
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
}
