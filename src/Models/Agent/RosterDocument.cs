using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace AIShiftImporter.Models;

/// <summary>Tracks the source material available to the model and which sheets it has inspected.</summary>
public sealed class RosterDocument
{
    /// <summary>Creates a plain-text schedule.</summary>
    /// <param name="text">Bounded file text.</param>
    public RosterDocument(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        _assignments = new(text);
    }

    /// <summary>Creates a verified image schedule.</summary>
    /// <param name="image">Original image.</param>
    /// <param name="mediaType">Detected image format.</param>
    public RosterDocument(Upload image, string mediaType)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);
        Image = image;
        MediaType = mediaType;
    }

    /// <summary>Creates a workbook that requires inspection of every sheet.</summary>
    /// <param name="sheets">All worksheets including legends.</param>
    public RosterDocument(IEnumerable<Worksheet> sheets)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        _sheets = sheets.ToDictionary(sheet => sheet.Name, StringComparer.Ordinal);
        if (_sheets.Count == 0)
        {
            throw new ArgumentException("A workbook must contain a sheet.", nameof(sheets));
        }

        SheetNames = [.. _sheets.Keys];
    }

    /// <summary>Finds employee numbers in the original text independently of the model.</summary>
    public IReadOnlySet<EmployeeNumber>? PersonnelNumbers()
    {
        if (Image is not null)
        {
            return null;
        }

        var source = Text ?? string.Join(Environment.NewLine,
            _sheets.Values.SelectMany(sheet => sheet.Rows).SelectMany(row => row));
        return Regex.Matches(source, @"\bE[0-9]+\b")
            .Select(m => new EmployeeNumber(m.Value)).ToHashSet();
    }

    /// <summary>Marks an existing sheet as inspected and returns its contents.</summary>
    /// <param name="name">Name requested by the model.</param>
    public Worksheet? ReadSheet(string name)
    {
        if (!_sheets.TryGetValue(name, out var sheet))
        {
            return null;
        }

        _read.Add(name);
        return sheet;
    }

    /// <summary>Restores unambiguous text citations without changing a proposed shift or review reason.</summary>
    /// <param name="command">The original tool submission.</param>
    public SubmitRoster ResolveTextReferences(SubmitRoster command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_assignments is null || command.Proofs.IsDefault || command.Rows.Length != command.Proofs.Length
            || !_assignments.Covers(command.Rows))
        {
            return command;
        }

        return command with
        {
            Proofs = [.. command.Proofs.Select((proof, i) => _assignments.Resolve(command.Rows[i], proof))]
        };
    }

    /// <summary>Verifies the cited source locations before publication.</summary>
    /// <param name="command">Draft rows and their corresponding source excerpts.</param>
    public bool Supports(SubmitRoster command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (Image is not null || command.Proofs.IsDefault || command.Proofs.Length != command.Rows.Length)
        {
            return false;
        }

        if (_assignments is not null)
        {
            return _assignments.Covers(command.Rows)
                && command.Proofs.Select((proof, i) => _assignments.Confirms(command.Rows[i], proof)).All(ok => ok);
        }

        return command.Proofs.Select((proof, i) => proof?.Supports(command.Rows[i], _sheets) == true)
            .All(valid => valid);
    }

    /// <summary>Checks independently countable shift occurrences against the submitted rows.</summary>
    /// <param name="rows">Proposed shifts including repeated personnel numbers.</param>
    public bool CoversSchedule(IReadOnlyList<Draft> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return _assignments?.Covers(rows) ?? ScheduleCoverage.SheetsMatch(_sheets.Values, rows);
    }

    /// <summary>Gets the complete text for a plain-text input.</summary>
    public string? Text { get; }

    /// <summary>Gets the image for a photographed schedule.</summary>
    public Upload? Image { get; }

    /// <summary>Gets the detected media type for an image.</summary>
    public string? MediaType { get; }

    /// <summary>Gets the ordered worksheet index.</summary>
    public ImmutableArray<string> SheetNames { get; } = [];

    /// <summary>Gets whether the report contains worksheets.</summary>
    public bool IsWorkbook => !SheetNames.IsEmpty;

    /// <summary>Gets whether all worksheets have been inspected.</summary>
    public bool Complete => _read.Count == _sheets.Count;

    private readonly TextAssignments? _assignments;
    private readonly Dictionary<string, Worksheet> _sheets = [];
    private readonly HashSet<string> _read = [];
}
