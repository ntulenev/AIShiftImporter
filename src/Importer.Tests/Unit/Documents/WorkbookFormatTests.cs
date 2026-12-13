using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using AIShiftImporter.Documents;
using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class WorkbookFormatTests
{
    [Fact]
    public void WorksheetDatesAndTimestampsUseUnambiguousLocalTime()
    {
        var date = new DateTime(2026, 12, 19);
        var workbook = Workbook(1, date.ToOADate().ToString(CultureInfo.InvariantCulture), dateCell: true);
        var evening = date.AddHours(20.5).ToOADate().ToString(CultureInfo.InvariantCulture);
        var timestamp = Workbook(1, evening, dateCell: true);

        Open(workbook).ReadSheet("Sheet1")!.Rows.Single().Single().Should().Be("2026-12-19");
        Open(timestamp).ReadSheet("Sheet1")!.Rows.Single().Single().Should().Be("2026-12-19T20:30:00");
    }

    [Fact]
    public void SixSheetsAreAllowedButSevenCannotBePartiallyRead()
    {
        var document = Open(Workbook(6, "E104"));
        document.SheetNames.Should().HaveCount(6);
        document.PersonnelNumbers().Should().Equal(new EmployeeNumber("E104"));
        FluentActions.Invoking(() => Open(Workbook(7, "E104"))).Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void ReadingBudgetIncludesEverySheet()
    {
        var text = new string('a', 8000);
        Open(Workbook(1, text)).ReadSheet("Sheet1")!.Rows.Single().Single().Should().Be(text);
        FluentActions.Invoking(() => Open(Workbook(2, text))).Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void DamagedWorkbookIsReportedAsAnInvalidFile()
    {
        var file = Workbook(1, "E104", broken: true);
        FluentActions.Invoking(() => Open(file)).Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void AmbiguousWorksheetNamesAndBrokenArchivesCannotReachTheAgent()
    {
        FluentActions.Invoking(() => Open(Workbook(2, "E104", duplicate: true)))
            .Should().ThrowExactly<InvalidDataException>();
        FluentActions.Invoking(() => Open(new Upload("bad.xlsx", "broken"u8)))
            .Should().ThrowExactly<InvalidDataException>();
    }

    private static RosterDocument Open(Upload file)
    {
        var job = new Job(Guid.NewGuid(), new(1), file);
        return new WorkbookFormat().TryOpen(file, job.Trace, CancellationToken.None)!;
    }

    private static Upload Workbook(int count, string value, bool broken = false, bool dateCell = false,
        bool duplicate = false)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var sheets = new XElement(_main + "sheets");
            var relationships = new XElement(_package + "Relationships");
            if (dateCell)
            {
                relationships.Add(new XElement(_package + "Relationship", new XAttribute("Id", "styles"),
                    new XAttribute("Target", "styles.xml"), new XAttribute("Type", $"{_office}/styles")));
                Write(archive, "xl/styles.xml", $"""
                    <styleSheet xmlns="{_main}">
                      <cellXfs count="2">
                        <xf numFmtId="0"/>
                        <xf numFmtId="22" applyNumberFormat="1"/>
                      </cellXfs>
                    </styleSheet>
                    """);
            }

            for (int i = 1; i <= count; i++)
            {
                var id = $"rId{i}";
                var path = $"worksheets/sheet{i}.xml";
                sheets.Add(new XElement(_main + "sheet", new XAttribute("name", duplicate ? "One" : $"Sheet{i}"),
                    new XAttribute("sheetId", i), new XAttribute(_office + "id", id)));
                relationships.Add(new XElement(_package + "Relationship", new XAttribute("Id", id),
                    new XAttribute("Target", path), new XAttribute("Type", $"{_office}/worksheet")));
                var cell = new XElement(_main + "c", new XAttribute("r", "A1"));
                if (dateCell)
                {
                    cell.Add(new XAttribute("t", "n"), new XAttribute("s", 1), new XElement(_main + "v", value));
                }
                else
                {
                    cell.Add(new XAttribute("t", "inlineStr"),
                        new XElement(_main + "is", new XElement(_main + "t", value)));
                }
                var row = new XElement(_main + "row", new XAttribute("r", 1), cell);
                var sheet = new XElement(_main + "worksheet", new XElement(_main + "sheetData", row));
                Write(archive, "xl/" + path, broken ? "<worksheet" : sheet.ToString());
            }

            var workbook = new XElement(_main + "workbook", new XAttribute(XNamespace.Xmlns + "r", _office), sheets);
            Write(archive, "xl/workbook.xml", workbook.ToString());
            Write(archive, "xl/_rels/workbook.xml.rels", relationships.ToString());
        }

        return new Upload("schedule.xlsx", buffer.ToArray());
    }

    private static void Write(ZipArchive archive, string name, string xml)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open(), Encoding.UTF8);
        writer.Write(xml);
    }

    private static readonly XNamespace _main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace _office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace _package = "http://schemas.openxmlformats.org/package/2006/relationships";
}
