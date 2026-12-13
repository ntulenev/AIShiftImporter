using System.Globalization;

namespace AIShiftImporter.Models;

/// <summary>Counts assignments independently of the model on monthly grids.</summary>
internal static class ScheduleCoverage
{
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
