using System.Globalization;
using System.Text.RegularExpressions;

namespace AIShiftImporter.Models;

/// <summary>Counts assignments independently of the model on dated lines and monthly grids.</summary>
internal static class ScheduleCoverage
{
    internal static bool TextMatches(string source, IReadOnlyList<Draft> rows)
    {
        var remaining = rows.ToList();
        foreach (var line in source.Split(LINE_BREAK))
        {
            var ids = Regex.Matches(line, @"\bE[0-9]+\b");
            var dates = Regex.Matches(line, @"\b\d{4}-\d{2}-\d{2}\b");
            var hours = Regex.Matches(line, @"\b\d{2}:\d{2}\b");
            if (ids.Count == 0 && dates.Count == 0 && hours.Count == 0)
            {
                continue;
            }

            if (ids.Count != 1 || dates.Count > 1 || hours.Count is not (0 or 2))
            {
                return false;
            }

            var index = remaining.FindIndex(row => row.EmployeeId == ids[0].Value
                && (dates.Count == 0 || dates[0].Value == row.Date)
                && (hours.Count == 0 || (hours[0].Value == row.Start && hours[1].Value == row.End)));
            if (index < 0)
            {
                return false;
            }

            remaining.RemoveAt(index);
        }

        return remaining.Count == 0;
    }

    internal static bool SheetsMatch(IEnumerable<Worksheet> sheets, IReadOnlyList<Draft> rows)
    {
        var remaining = rows.ToList();
        var grid = false;
        foreach (var sheet in sheets)
        {
            if (sheet.Rows.Length < FIRST_DATA_ROW || sheet.Rows[0].IsEmpty
                || !DateTime.TryParseExact(sheet.Rows[0][0], "MMMM yyyy", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var month))
            {
                continue;
            }

            grid = true;
            var header = sheet.Rows[1];
            foreach (var cells in sheet.Rows.Skip(FIRST_DATA_ROW).Where(r => !r.IsEmpty && EmployeeNumber.IsValid(r[0])))
            {
                for (int i = 1; i < cells.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(cells[i]))
                    {
                        continue;
                    }

                    if (i >= header.Length || !int.TryParse(header[i], out var day)
                        || day < 1 || day > DateTime.DaysInMonth(month.Year, month.Month))
                    {
                        return false;
                    }

                    var date = month.AddDays(day - 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    var index = remaining.FindIndex(row => row.EmployeeId == cells[0] && row.Date == date);
                    if (index < 0)
                    {
                        return false;
                    }

                    remaining.RemoveAt(index);
                }
            }
        }

        return !grid || remaining.Count == 0;
    }

    internal const char LINE_BREAK = '\n';
    internal const int FIRST_DATA_ROW = 2;
}
