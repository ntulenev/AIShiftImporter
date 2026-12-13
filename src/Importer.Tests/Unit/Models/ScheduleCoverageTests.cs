using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ScheduleCoverageTests
{
    [Fact]
    public void OneEmployeeCanHaveSeveralIndependentShifts()
    {
        var source = new RosterDocument("E104 2026-12-19 20:00–08:00\nE104 2026-12-20 20:00–08:00");
        source.CoversSchedule([_first]).Should().BeFalse();
        source.CoversSchedule([_first, _first]).Should().BeFalse();
        source.CoversSchedule([_second, _first]).Should().BeTrue();
        source.CoversSchedule([_first, _second with { End = "09:00" }]).Should().BeFalse();
    }

    [Fact]
    public void EveryMarkedDayNeedsItsOwnMatchingRow()
    {
        var source = new RosterDocument([new Worksheet("Duty",
            [["December 2026"], ["Staff", "19", "20"], ["E104", "N", "N"]])]);
        source.CoversSchedule([_first]).Should().BeFalse();
        source.CoversSchedule([_first, _first]).Should().BeFalse();
        source.CoversSchedule([_first, _second]).Should().BeTrue();
    }

    [Fact]
    public void QuotesMustBelongToTheProposedAssignment()
    {
        const string note = "E104 2026-12-19 20:00 to 08:00";
        var text = new RosterDocument(note);
        text.Supports(new([_first], "", "", [new("", [], 1, note)])).Should().BeTrue();
        text.Supports(new([_second], "", "", [new("", [], 1, note)])).Should().BeFalse();
        text.Supports(new([_first], "", "", [new("", [], 2, note)])).Should().BeFalse();
        text.Supports(new([_first], "", "", [new("", [], 1, note + "!")])).Should().BeFalse();
        var sheet = new RosterDocument([new Worksheet("Duty",
            [["December 2026"], ["Staff", "19"], ["E104", "N"]]),
            new Worksheet("Legend", [["N", "20:00", "08:00"]])]);
        var proof = new ShiftEvidence("Duty", ["A3", "B3"], 0, "E104 | N");
        sheet.Supports(new([_first], "", "", [proof])).Should().BeTrue();
        sheet.Supports(new([_second], "", "", [proof])).Should().BeFalse();
        sheet.Supports(new([_first], "", "", [proof with { Cells = ["A3", "B4"] }])).Should().BeFalse();
        sheet.Supports(new([_first], "", "", [proof with { Sheet = "Missing" }])).Should().BeFalse();
    }

    private static readonly Draft _first = new("E104", "2026-12-19", "20:00", "08:00");
    private static readonly Draft _second = _first with { Date = "2026-12-20" };
}
