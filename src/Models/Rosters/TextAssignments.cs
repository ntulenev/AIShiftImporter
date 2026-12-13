using System.Globalization;
using System.Text.RegularExpressions;

namespace AIShiftImporter.Models;

/// <summary>Indexes complete, unambiguous local shifts using their physical lines in a partner document.</summary>
internal sealed class TextAssignments
{
    internal TextAssignments(string text)
    {
        int number = 0;
        foreach (var raw in text.Split(ScheduleCoverage.LINE_BREAK))
        {
            number++;
            var line = raw.Trim();
            var ids = _employee.Matches(line);
            var dates = _date.Matches(line);
            var hours = _time.Matches(line);
            if (_uncertain.IsMatch(line))
            {
                return;
            }

            if (ids.Count == 0 && dates.Count == 0 && hours.Count == 0)
            {
                continue;
            }

            if (ids.Count != 1 || dates.Count != 1 || hours.Count != TIME_COUNT
                || !DateOnly.TryParseExact(dates[0].Value, _formats, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var day))
            {
                return;
            }

            var row = new Draft(ids[0].Value, day.ToString(ISO_DATE, CultureInfo.InvariantCulture),
                hours[0].Value, hours[1].Value);
            if (!_locations.TryAdd(row, new("", [], number, line)))
            {
                return;
            }
        }

        _complete = _locations.Count > 0;
    }

    internal bool Covers(IReadOnlyList<Draft> rows) => _complete && _locations.Count == rows.Count
        && _locations.Keys.ToHashSet().SetEquals(rows);

    internal bool Confirms(Draft row, ShiftEvidence? claim) =>
        claim is { Sheet: "", Cells.IsDefaultOrEmpty: true } && !claim.Cells.IsDefault
        && _locations.TryGetValue(row, out var source)
        && claim.Line == source.Line && claim.SourceText == source.SourceText;

    internal ShiftEvidence? Resolve(Draft row, ShiftEvidence? claim)
    {
        if (claim is not { Sheet: "", Cells.IsDefaultOrEmpty: true, Line: >= 0 } || claim.Cells.IsDefault
            || string.IsNullOrWhiteSpace(claim.SourceText) || !_locations.TryGetValue(row, out var source))
        {
            return claim;
        }

        if (Confirms(row, claim))
        {
            return claim;
        }

        // A quotation can omit neutral boundary text, never a condition or part of a shift.
        var quote = claim.SourceText.Trim();
        if (quote.Length == 0 || !source.SourceText.Contains(quote, StringComparison.Ordinal)
            || _boundary.Replace(source.SourceText, "") != _boundary.Replace(quote, ""))
        {
            return claim;
        }

        return source;
    }

    private const int TIME_COUNT = 2;
    private const string ISO_DATE = "yyyy-MM-dd";
    private static readonly string[] _formats = [ISO_DATE, "MMMM d, yyyy", "MMMM dd, yyyy"];
    private static readonly Regex _employee = new(@"\bE[0-9]+\b");
    private static readonly Regex _time = new(@"\b\d{2}:\d{2}\b");
    private static readonly Regex _date = new(
        @"\b(?:\d{4}-\d{2}-\d{2}|(?:January|February|March|April|May|June|July|"
        + @"August|September|October|November|December) \d{1,2}, \d{4})\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex _boundary = new(@"^(?:on|for)\s+|[.]\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex _uncertain = new(
        @"\b(?:cancel(?:led|ed)?|not|tentative|unconfirmed|unless|if|pending|provisional|tbd)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private readonly Dictionary<Draft, ShiftEvidence> _locations = [];
    private readonly bool _complete;
}
