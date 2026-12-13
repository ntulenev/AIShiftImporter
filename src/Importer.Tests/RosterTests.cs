using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class RosterTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(Roster.MAX_ROWS + 1)]
    public void InvalidBatchSizeBlocksPublication(int count)
    {
        var rows = Enumerable.Repeat(_night, count).ToArray();
        var result = Roster.Create(Guid.NewGuid(), rows, _staff);
        result.IsValid.Should().BeFalse();
        result.Issue.Should().Contain(Roster.MAX_ROWS.ToString());
    }

    [Fact]
    public void EarlierOverlappingRowIsDetectedEvenWhenInputIsUnsorted()
    {
        var earlier = _night with { Start = "16:00", End = "20:01" };
        var result = Roster.Create(Guid.NewGuid(), [_night, earlier], _staff);
        result.IsValid.Should().BeFalse();
        result.Issue.Should().Contain("Overlapping shifts for E104");
    }

    [Fact]
    public void OvernightShiftEndsTheFollowingDay()
    {
        var result = Roster.Create(Guid.NewGuid(), [_night], _staff);
        result.IsValid.Should().BeTrue();
        var shift = result.Schedule!.Shifts.Should().ContainSingle().Which;
        shift.End.Should().Be(new DateTime(2026, 12, 6, 8, 0, 0));
        (shift.End - shift.Start).Should().Be(TimeSpan.FromHours(12));
    }

    [Theory]
    [InlineData("E999", "2026-12-06", "10:00", "12:00")]
    [InlineData("E104", "2026-12-06", "07:59", "10:00")]
    [InlineData("E104", "2026-02-29", "08:00", "16:00")]
    [InlineData("E104", "2026-12-06", "08:00", "08:00")]
    [InlineData("E104", "2026-12-06", "25:00", "08:00")]
    [InlineData("E104", "2026-12-06", "09:00", "25:00")]
    [InlineData("E104", "9999-12-31", "20:00", "08:00")]
    [InlineData("E104", "0001-01-01", "20:00", "08:00")]
    [InlineData("e104", "2026-12-06", "08:00", "16:00")]
    public void InvalidRowBlocksEntireFile(string id, string date, string start, string end)
    {
        var result = Roster.Create(Guid.NewGuid(), [_night, new(id, date, start, end)], _staff);
        result.IsValid.Should().BeFalse();
        result.Issue.Should().NotBeNull();
    }

    [Fact]
    public void AdjacentIntervalsAreAllowed()
    {
        var result = Roster.Create(Guid.NewGuid(), [_night, new("E104", "2026-12-06", "08:00", "12:00")],
            _staff);
        result.IsValid.Should().BeTrue();
        result.Schedule!.Shifts.Length.Should().Be(2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("E104\0")]
    public void InvalidNumbersCannotReachDirectoryQueries(string value) =>
        FluentActions.Invoking(() => new EmployeeNumber(value))
            .Should().ThrowExactly<ArgumentException>();

    [Fact]
    public void PublishedIntervalsCannotBeEmptyReversedOrLongerThanOneNight()
    {
        var id = Guid.NewGuid();
        var employee = _staff[0].Id;
        var start = new DateTime(2026, 12, 5, 20, 0, 0);
        FluentActions.Invoking(() => new Shift(employee, start, start, id))
            .Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new Shift(employee, start, start.AddHours(-1), id))
            .Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new Shift(employee, start, start.AddDays(1), id))
            .Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new Shift(employee, start,
                DateTime.SpecifyKind(start.AddHours(1), DateTimeKind.Utc), id))
            .Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void VerifiedBatchIsIndependentOfTheDraftAndAllowsConcurrentStaff()
    {
        var id = Guid.NewGuid();
        var second = new Employee(new EmployeeNumber("E207"), "Ethan", "Support");
        Draft[] drafts = [_night, _night with { EmployeeId = "E207" }];
        var result = Roster.Create(id, drafts, [.. _staff, second]);
        drafts[0] = drafts[1];
        result.IsValid.Should().BeTrue();
        var roster = result.Schedule!;
        roster.ImportId.Should().Be(id);
        roster.Shifts[0].EmployeeId.Should().Be(new EmployeeNumber("E104"));
        roster.Shifts[0].Overlaps(roster.Shifts[1]).Should().BeFalse();
    }

    private static readonly Draft _night = new("E104", "2026-12-05", "20:00", "08:00");
    private static readonly Employee[] _staff = [new(new EmployeeNumber("E104"), "Anna", "Support")];
}
