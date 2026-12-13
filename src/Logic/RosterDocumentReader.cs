using System.Collections.Immutable;
using System.Globalization;
using System.IO.Compression;
using System.Net.Mime;
using System.Text;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using ExcelDataReader;
using ExcelDataReader.Exceptions;

namespace AIShiftImporter.Logic;

/// <summary>Builds a bounded, isolated view of a single upload for the model.</summary>
public sealed class RosterDocumentReader : IRosterDocumentReader
{
    static RosterDocumentReader()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <inheritdoc />
    public RosterDocument Open(Upload file, ProcessingTrace trace, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(trace);
        ct.ThrowIfCancellationRequested();
        switch (Path.GetExtension(file.Name).ToLowerInvariant())
        {
            case ".xlsx":
                var workbook = LoadSheets(file, ct);
                trace.Append(new("table_list", string.Join(", ", workbook.SheetNames)));
                return workbook;
            case ".jpg":
            case ".jpeg":
            case ".png":
                bool png = file.Content.StartsWith(_png);
                if (!png && !file.Content.StartsWith(_jpeg))
                {
                    throw new InvalidDataException();
                }

                var mime = png ? MediaTypeNames.Image.Png : MediaTypeNames.Image.Jpeg;
                trace.Append(new("inspect_image", $"Roster image · {mime}"));
                return new(file, mime);
            default:
                var text = _utf8.GetString(file.Content);
                if (text.Length > MAX_CHARS || text.Contains(char.MinValue))
                {
                    throw new InvalidDataException();
                }

                trace.Append(new("read_file", $"Read the full text · {text.Length} characters"));
                return new(text);
        }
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
            int chars = 0;
            do
            {
                List<ImmutableArray<string>> rows = [];
                if (sheets.Count >= MAX_SHEETS)
                {
                    throw new InvalidDataException();
                }

                while (reader.Read())
                {
                    ct.ThrowIfCancellationRequested();
                    var row = Enumerable.Range(0, reader.FieldCount).Select(i => Format(reader.GetValue(i)))
                        .ToImmutableArray();
                    chars += row.Sum(cell => cell.Length + CELL_OVERHEAD) + 1;
                    if (chars > MAX_CHARS)
                    {
                        throw new InvalidDataException();
                    }

                    rows.Add(row);
                }

                sheets.Add(new(reader.Name, [.. rows]));
            } while (reader.NextResult());

            return new(sheets);
        }
        catch (Exception ex) when (ex is ExcelReaderException or System.Xml.XmlException or ArgumentException)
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
    private static readonly UTF8Encoding _utf8 = new(false, true);
    private static readonly byte[] _png = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] _jpeg = [255, 216, 255];
}
