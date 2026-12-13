using AIShiftImporter.Models;
using Xunit;

namespace Importer.Tests;

public sealed class RosterTests
{
    [Fact]
    public void OvernightShiftEndsTheFollowingDay()
    {
        var result = Roster.Check(Guid.NewGuid(), [_night], _staff);
        Assert.Null(result.Issue);
        var shift = Assert.Single(result.Shifts);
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
        var result = Roster.Check(Guid.NewGuid(), [_night, new(id, date, start, end)], _staff);
        Assert.NotNull(result.Issue);
        Assert.Empty(result.Shifts);
    }

    [Fact]
    public void AdjacentIntervalsAreAllowed()
    {
        var result = Roster.Check(Guid.NewGuid(), [_night, new("E104", "2026-12-06", "08:00", "12:00")], _staff);
        Assert.Equal(2, result.Shifts.Count);
    }

    private static readonly Draft _night = new("E104", "2026-12-05", "20:00", "08:00");
    private static readonly Employee[] _staff = [new("E104", "Анна", "Поддержка")];
}
