using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AIShiftImporter.Models;

/// <summary>Source coordinates and a verbatim excerpt for one proposed assignment.</summary>
/// <param name="Sheet">Worksheet name or an empty string for plain text.</param>
/// <param name="Cells">Employee and shift coordinates in A1 notation.</param>
/// <param name="Line">One-based text line or zero for a workbook.</param>
/// <param name="SourceText">Exact line or the two cell values joined by a vertical bar.</param>
public sealed record ShiftEvidence(string Sheet, ImmutableArray<string> Cells, int Line, string SourceText)
{
    internal bool Supports(Draft row, string[] lines, IReadOnlyDictionary<string, Worksheet> sheets)
    {
        if (string.IsNullOrWhiteSpace(SourceText) || Cells.IsDefault || Sheet is null)
        {
            return false;
        }

        if (lines.Length > 0)
        {
            return Line > 0 && Line <= lines.Length && Sheet.Length == 0 && Cells.IsEmpty
                && SourceText == lines[Line - 1].Trim()
                && ScheduleCoverage.TextMatches(SourceText, [row])
                && DateOnly.TryParseExact(row.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date)
                && (SourceText.Contains(row.Date, StringComparison.Ordinal)
                    || SourceText.Contains(date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture),
                        StringComparison.OrdinalIgnoreCase))
                && SourceText.Contains(row.Start, StringComparison.Ordinal)
                && SourceText.Contains(row.End, StringComparison.Ordinal);
        }

        if (Line != 0 || !sheets.TryGetValue(Sheet, out var sheet) || Cells.Length != COORDINATES
            || !TryCell(Cells[0], out int r, out int employee) || !TryCell(Cells[1], out int other, out int c)
            || employee != 0 || r != other || r < ScheduleCoverage.FIRST_DATA_ROW || r >= sheet.Rows.Length
            || c <= 0 || c >= sheet.Rows[r].Length || c >= sheet.Rows[1].Length || sheet.Rows[0].IsEmpty
            || sheet.Rows[r][0] != row.EmployeeId)
        {
            return false;
        }

        var mark = sheet.Rows[r][c];
        if (string.IsNullOrWhiteSpace(mark) || SourceText != $"{row.EmployeeId} | {mark}"
            || !DateOnly.TryParseExact($"{sheet.Rows[1][c]} {sheet.Rows[0][0]}", "d MMMM yyyy",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) != row.Date)
        {
            return false;
        }

        var legend = sheets.Values.SelectMany(s => s.Rows)
            .Where(cells => cells.Length >= LEGEND_COLUMNS && cells[0] == mark).ToArray();
        return legend.Length == 1 && legend[0][1] == row.Start && legend[0][END_COLUMN].Split(SPACE)[0] == row.End;
    }

    private static bool TryCell(string? address, out int row, out int column)
    {
        row = column = 0;
        var match = Regex.Match(address ?? "", @"^([A-Z]{1,3})([1-9]\d{0,6})\z");
        if (!match.Success)
        {
            return false;
        }

        foreach (char letter in match.Groups[1].Value)
        {
            column = column * ALPHABET_SIZE + letter - FIRST_LETTER + 1;
        }

        column--;
        row = int.Parse(match.Groups[ROW_GROUP].Value, CultureInfo.InvariantCulture) - 1;
        return true;
    }

    private const int LEGEND_COLUMNS = 3;
    private const int END_COLUMN = 2;
    private const int ROW_GROUP = 2;
    private const char SPACE = ' ';
    private const int COORDINATES = 2;
    private const int ALPHABET_SIZE = 26;
    private const char FIRST_LETTER = 'A';
}
