using AIShiftImporter.Models;
using Xunit;

namespace Importer.Tests;

public sealed class RosterTests
{
    [Fact]
    public void OvernightShiftEndsTheFollowingDay()
    {
        var result = Roster.Create(Guid.NewGuid(), [_night], _staff, out var issue);
        Assert.Null(issue);
        var shift = Assert.Single(result!.Shifts);
        Assert.Equal(new DateTime(2026, 12, 6, 8, 0, 0), shift.End);
        Assert.Equal(TimeSpan.FromHours(12), shift.End - shift.Start);
    }

    [Theory]
    [InlineData("E999", "2026-12-06", "10:00", "12:00")]
    [InlineData("E104", "2026-12-06", "07:59", "10:00")]
    [InlineData("E104", "2026-02-29", "08:00", "16:00")]
    [InlineData("E104", "2026-12-06", "08:00", "08:00")]
    [InlineData("E104", "2026-12-06", "25:00", "08:00")]
    public void InvalidRowBlocksEntireFile(string id, string date, string start, string end)
    {
        var result = Roster.Create(Guid.NewGuid(), [_night, new(id, date, start, end)], _staff, out var issue);
        Assert.NotNull(issue);
        Assert.Null(result);
    }

    [Fact]
    public void AdjacentIntervalsAreAllowed()
    {
        var result = Roster.Create(Guid.NewGuid(), [_night, new("E104", "2026-12-06", "08:00", "12:00")],
            _staff, out var issue);
        Assert.Null(issue);
        Assert.Equal(2, result!.Shifts.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("E104\0")]
    public void InvalidNumbersCannotReachDirectoryQueries(string value) =>
        Assert.Throws<ArgumentException>(() => new EmployeeNumber(value));

    [Fact]
    public void PublishedIntervalsCannotBeEmptyReversedOrLongerThanOneNight()
    {
        var id = Guid.NewGuid();
        var employee = _staff[0].Id;
        var start = new DateTime(2026, 12, 5, 20, 0, 0);
        Assert.Throws<ArgumentException>(() => new Shift(employee, start, start, id));
        Assert.Throws<ArgumentException>(() => new Shift(employee, start, start.AddHours(-1), id));
        Assert.Throws<ArgumentException>(() => new Shift(employee, start, start.AddDays(1), id));
        Assert.Throws<ArgumentException>(() =>
            new Shift(employee, start, DateTime.SpecifyKind(start.AddHours(1), DateTimeKind.Utc), id));
    }

    [Fact]
    public void VerifiedBatchIsIndependentOfTheDraftAndAllowsConcurrentStaff()
    {
        var id = Guid.NewGuid();
        var second = new Employee(new EmployeeNumber("E207"), "Ethan", "Support");
        Draft[] drafts = [_night, _night with { EmployeeId = "E207" }];
        var roster = Roster.Create(id, drafts, [.. _staff, second], out var issue);
        drafts[0] = drafts[1];
        Assert.Null(issue);
        Assert.Equal(id, roster!.ImportId);
        Assert.Equal(new EmployeeNumber("E104"), roster.Shifts[0].EmployeeId);
        Assert.False(roster.Shifts[0].Overlaps(roster.Shifts[1]));
    }

    private static readonly Draft _night = new("E104", "2026-12-05", "20:00", "08:00");
    private static readonly Employee[] _staff = [new(new EmployeeNumber("E104"), "Anna", "Support")];
}
