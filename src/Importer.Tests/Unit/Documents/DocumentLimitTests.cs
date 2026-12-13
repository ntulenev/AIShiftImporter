using System.Text;
using AIShiftImporter.Documents;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class DocumentLimitTests
{
    [Theory]
    [InlineData("invalid.csv")]
    [InlineData("invalid.txt")]
    public void InvalidEncodingIsReportedAsAnInvalidDocument(string name)
    {
        var job = new Job(Guid.NewGuid(), new(1), new Upload(name, [0xC3, 0x28]));
        Action read = name.EndsWith(".csv", StringComparison.Ordinal)
            ? () => new CsvRosterParser().TryParse(job.File, job.Trace, CancellationToken.None)
            : () => new TextFormat().TryOpen(job.File, job.Trace, CancellationToken.None);

        read.Should().ThrowExactly<InvalidDataException>().WithInnerException<DecoderFallbackException>();
        job.Trace.Snapshot().Should().ContainSingle();
    }

    [Fact]
    public void CsvAtCapacityIsAcceptedButOneMoreRowBlocksTheEntireFile()
    {
        const string header = "employee_id,shift_date,start_time,end_time\n";
        const string row = "E104,2026-12-19,20:00,08:00\n";
        var text = header + string.Concat(Enumerable.Repeat(row, Roster.MAX_ROWS));
        var parser = new CsvRosterParser();
        var job = JobFor("roster.csv", text);

        var full = parser.TryParse(job.File, job.Trace, CancellationToken.None);
        var oversized = JobFor("larger.csv", text + row);
        var rejected = parser.TryParse(oversized.File, oversized.Trace, CancellationToken.None);

        full!.Rows.Should().HaveCount(Roster.MAX_ROWS);
        full.Issue.Should().BeNull();
        rejected!.Rows.Should().BeEmpty();
        rejected.Issue.Should().Contain(Roster.MAX_ROWS.ToString());
    }

    [Fact]
    public void TextLimitCountsCharactersAndPreservesTheEntireInput()
    {
        var job = JobFor("note.txt", new string('é', 16000));
        var format = new TextFormat();
        var document = format.TryOpen(job.File, job.Trace, CancellationToken.None);

        document!.Text.Should().Be(new string('é', 16000));
        job.Trace.Snapshot().Last().Detail.Should().Contain("16000");
    }

    [Theory]
    [InlineData(16001, 'a')]
    [InlineData(1, '\0')]
    public void InvalidTextNeverProducesPartialEvidence(int length, char value)
    {
        var job = JobFor("schedule.txt", new string(value, length));
        var read = () => new TextFormat().TryOpen(job.File, job.Trace, CancellationToken.None);

        read.Should().ThrowExactly<InvalidDataException>();
        job.Trace.Snapshot().Should().ContainSingle();
    }

    [Fact]
    public void UnsupportedFilesCannotUseTextAsAnImplicitFallback()
    {
        var job = JobFor("note.bin", "E104");
        var reader = new RosterDocumentReader([new TextFormat()]);
        var read = () => reader.Open(job.File, job.Trace, CancellationToken.None);

        read.Should().ThrowExactly<InvalidDataException>();
        job.Trace.Snapshot().Should().ContainSingle();
    }

    [Fact]
    public void EmptyUploadsAndEmptyWorkbooksAreRejected()
    {
        FluentActions.Invoking(() => new Upload("blank.csv", []))
            .Should().ThrowExactly<ArgumentException>().WithParameterName("content");
        FluentActions.Invoking(() => new RosterDocument(Array.Empty<Worksheet>()))
            .Should().ThrowExactly<ArgumentException>().WithParameterName("sheets");
    }

    [Fact]
    public void UnknownAndRepeatedSheetReadsCannotSubstituteForReadingTheLegend()
    {
        var schedule = new Worksheet("Schedule", [["E104", "N"]]);
        var legend = new Worksheet("Legend", [["N", "20:00-08:00"]]);
        var document = new RosterDocument([schedule, legend]);

        document.ReadSheet("schedule").Should().BeNull();
        document.ReadSheet("Schedule").Should().BeSameAs(schedule);
        document.ReadSheet("Schedule").Should().BeSameAs(schedule);
        document.Complete.Should().BeFalse();
        document.ReadSheet("Legend").Should().BeSameAs(legend);
        document.Complete.Should().BeTrue();
    }

    private static Job JobFor(string name, string text) =>
        new(Guid.NewGuid(), new(1), new(name, Encoding.UTF8.GetBytes(text)));
}
