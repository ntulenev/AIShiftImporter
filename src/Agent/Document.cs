using System.Globalization;
using System.IO.Compression;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AIShiftImporter.Models;
using ExcelDataReader;
using ExcelDataReader.Exceptions;

namespace AIShiftImporter.Agent;

/// <summary>Builds a bounded, isolated view of a single upload for the model.</summary>
internal sealed class Document
{
    static Document()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    internal static Document Open(Upload file, List<Evidence> trace, CancellationToken ct)
    {
        var document = new Document();
        switch (Path.GetExtension(file.Name).ToLowerInvariant())
        {
            case ".xlsx":
                document.LoadSheets(file.Content, ct);
                var names = document._sheets.Keys.ToArray();
                trace.Add(new("table_list", string.Join(", ", names)));
                var index = JsonSerializer.Serialize(new { sheets = names });
                document.Content = [new { type = TEXT_INPUT, text = index }];
                break;
            case ".jpg":
            case ".jpeg":
            case ".png":
                bool png = file.Content.AsSpan().StartsWith(_png);
                if (!png && !file.Content.AsSpan().StartsWith(_jpeg))
                {
                    throw new InvalidDataException();
                }

                var mime = png ? MediaTypeNames.Image.Png : MediaTypeNames.Image.Jpeg;
                trace.Add(new("inspect_image", $"Roster image · {mime}"));
                document.Content = [new
                {
                    type = "input_image", image_url = $"data:{mime};base64,{Convert.ToBase64String(file.Content)}"
                }];
                break;
            default:
                var text = _utf8.GetString(file.Content);
                if (text.Length > MAX_CHARS || text.Contains(char.MinValue))
                {
                    throw new InvalidDataException();
                }

                trace.Add(new("read_file", $"Read the full text · {text.Length} characters"));
                document.Source = text;
                document.Content = [new { type = TEXT_INPUT, text }];
                break;
        }

        return document;
    }

    internal object[] Content { get; private set; } = [];
    internal string? Source { get; private set; }
    internal bool IsWorkbook => _sheets.Count > 0;
    internal bool Complete => _read.Count == _sheets.Count;

    internal HashSet<string>? PersonnelNumbers()
    {
        if (!IsWorkbook && Source is null)
        {
            return null;
        }

        string source = Source ?? string.Join(Environment.NewLine, _sheets.Values);
        return Regex.Matches(source, @"\bE[0-9]+\b").Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
    }

    internal string ReadSheet(string sheet)
    {
        if (!_sheets.TryGetValue(sheet, out var text))
        {
            return "Unknown sheet";
        }

        _read.Add(sheet);
        return text;
    }

    // Adapted from SimpleAgent.Tools.SpreadsheetReader with smaller limits for whole-sheet tools.
    private void LoadSheets(byte[] bytes, CancellationToken ct)
    {
        using var stream = new MemoryStream(bytes, writable: false);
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
            int chars = 0;
            do
            {
                List<string[]> rows = [];
                if (_sheets.Count >= MAX_SHEETS)
                {
                    throw new InvalidDataException();
                }

                while (reader.Read())
                {
                    ct.ThrowIfCancellationRequested();
                    var row = Enumerable.Range(0, reader.FieldCount).Select(i => Format(reader.GetValue(i))).ToArray();
                    chars += row.Sum(cell => cell.Length + CELL_OVERHEAD) + 1;
                    if (chars > MAX_CHARS)
                    {
                        throw new InvalidDataException();
                    }

                    rows.Add(row);
                }

                _sheets.Add(reader.Name, JsonSerializer.Serialize(rows));
            } while (reader.NextResult());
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

    private const string TEXT_INPUT = "input_text";
    private const int MAX_EXPANDED_BYTES = 32 * 1024 * 1024;
    private const int MAX_CHARS = 16000;
    private const int MAX_SHEETS = 6;
    private const int CELL_OVERHEAD = 3;
    private static readonly UTF8Encoding _utf8 = new(false, true);
    private static readonly byte[] _png = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] _jpeg = [255, 216, 255];
    private readonly Dictionary<string, string> _sheets = [];
    private readonly HashSet<string> _read = [];
}
