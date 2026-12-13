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

    private static readonly Draft _first = new("E104", "2026-12-19", "20:00", "08:00");
    private static readonly Draft _second = _first with { Date = "2026-12-20" };
}
