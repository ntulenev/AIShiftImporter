using System.Collections.Immutable;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using ExcelDataReader;
using ExcelDataReader.Exceptions;

namespace AIShiftImporter.Documents;

/// <summary>Reads all worksheets within the expanded size, sheet count and character limits.</summary>
public sealed class WorkbookFormat : IDocumentFormat
{
    static WorkbookFormat()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <inheritdoc />
    public RosterDocument? TryOpen(Upload file, ProcessingTrace trace, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(trace);
        ct.ThrowIfCancellationRequested();
        if (!file.Name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var workbook = LoadSheets(file, ct);
        trace.Append(new("table_list", string.Join(", ", workbook.SheetNames)));
        return workbook;
    }

    // Adapted from SimpleAgent.Tools.SpreadsheetReader with smaller limits for whole-sheet tools.
    private static RosterDocument LoadSheets(Upload file, CancellationToken ct)
    {
        using var stream = file.OpenRead();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            if (archive.Entries.Sum(entry => entry.Length) > MAX_EXPANDED_BYTES)
            {
                throw new InvalidDataException();
            }
        }

        stream.Position = 0;
        try
        {
            using var reader = ExcelReaderFactory.CreateOpenXmlReader(stream);
            List<Worksheet> sheets = [];
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
            int chars = 0;
            do
            {
                List<ImmutableArray<string>> rows = [];
                if (sheets.Count >= MAX_SHEETS || string.IsNullOrWhiteSpace(reader.Name) || !names.Add(reader.Name))
                {
                    throw new InvalidDataException();
                }

                while (reader.Read())
                {
                    ct.ThrowIfCancellationRequested();
                    var row = Enumerable.Range(0, reader.FieldCount).Select(i => Format(reader.GetValue(i)))
                        .ToImmutableArray();
                    chars += row.Sum(cell => cell.Length + CELL_OVERHEAD) + 1;
                    if (chars > MAX_CHARS || row.Any(value => value.Contains(char.MinValue)))
                    {
                        throw new InvalidDataException();
                    }

                    rows.Add(row);
                }

                sheets.Add(new(reader.Name, [.. rows]));
            } while (reader.NextResult());

            return new(sheets);
        }
        catch (Exception ex) when (ex is ExcelReaderException or System.Xml.XmlException or ArgumentException
            or OverflowException or FormatException or EndOfStreamException)
        {
            throw new InvalidDataException("Invalid workbook.", ex);
        }
    }

    private static string Format(object? value) => value switch
    {
        null or DBNull => string.Empty,
        DateTime date when date.TimeOfDay == TimeSpan.Zero => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime timestamp => timestamp.ToString("s", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    private const int MAX_EXPANDED_BYTES = 32 * 1024 * 1024;
    private const int MAX_CHARS = 16000;
    private const int MAX_SHEETS = 6;
    private const int CELL_OVERHEAD = 3;
}
