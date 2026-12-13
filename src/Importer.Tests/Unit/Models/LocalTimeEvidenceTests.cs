using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class LocalTimeEvidenceTests
{
    [Theory]
    [InlineData("2028-02-29", "20:00", "2028-03-01 08:00", "20:00", "08:00")]
    [InlineData("2027-12-31", "2027-12-31T23:15", "2028-01-01T04:30", "23:15", "04:30")]
    [InlineData("2027-01-03", "2027-01-03 08:00", "2027-01-03 17:00", "08:00", "17:00")]
    public void MatchingDatesDoNotChangeTheShift(string date, string start, string end, string from, string to)
    {
        var row = new Draft("E104", date, start, end);
        var command = new SubmitRoster([row], "Test", "Check employee");
        var normalized = command.NormalizeLocalTimes();
        normalized.Rows.Should().Equal(new Draft("E104", date, from, to));
        normalized.Issue.Should().Be(command.Issue);
        command.Rows.Should().Equal(row);
    }

    [Theory]
    [InlineData("20:00", "2026-12-19 08:00")]
    [InlineData("20:00", "2026-12-21 08:00")]
    [InlineData("08:00", "2026-12-20 17:00")]
    [InlineData("2026-12-18 20:00", "08:00")]
    [InlineData("20:00", "2026-12-20T08:00Z")]
    [InlineData("20:00", "2026-12-20 20:00")]
    [InlineData("", "2026-12-20 08:00")]
    public void InconsistentDatesRemainUnpublishable(string start, string end)
    {
        var row = new Draft("E104", "2026-12-19", start, end);
        var command = new SubmitRoster([row], "Test", "");
        var rows = command.NormalizeLocalTimes().Rows;
        rows.Should().Equal(row);
        Roster.Create(Guid.NewGuid(), rows, [new Employee(new("E104"), "Name", "Team")])
            .IsValid.Should().BeFalse();
    }

    [Fact]
    public void WorksheetRowMustAgreeWithBothCitedCells()
    {
        var book = new RosterDocument([new Worksheet("Schedule",
            [["December 2026"], ["Staff", "19"], ["E104", "N"]]),
            new Worksheet("Legend", [["N", "20:00", "08:00 next day"]])]);
        var proof = new ShiftEvidence("Schedule", ["A3", "B3"], 3, "E104 | N");
        var row = new Draft("E104", "2026-12-19", "20:00", "2026-12-20 08:00");
        var command = new SubmitRoster([row], "Test", "", [proof]).NormalizeLocalTimes();
        book.Supports(command).Should().BeTrue();
        book.Supports(command with { Proofs = [proof with { Line = 4 }] }).Should().BeFalse();
        book.Supports(command with { Rows = [row with { End = "09:00" }] }).Should().BeFalse();
    }
}
