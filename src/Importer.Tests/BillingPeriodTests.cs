using AIShiftImporter.Models;
using Xunit;

namespace Importer.Tests;

public sealed class BillingPeriodTests
{
    [Fact]
    public void FullLeapYearFitsButOneExtraDayDoesNot()
    {
        var first = new DateOnly(2024, 1, 1);
        var last = new DateOnly(2024, 12, 31);

        var period = Assert.IsType<BillingPeriod>(BillingPeriod.Create(first, last));
        Assert.Equal(first, period.From);
        Assert.Equal(last, period.To);
        Assert.Null(BillingPeriod.Create(first, last.AddDays(1)));
    }

    [Fact]
    public void ReversedDatesAndPostgresInfinityAreRejected()
    {
        var day = new DateOnly(2026, 12, 1);
        Assert.Null(BillingPeriod.Create(day, day.AddDays(-1)));
        Assert.Null(BillingPeriod.Create(DateOnly.MinValue, DateOnly.MinValue));
        Assert.Null(BillingPeriod.Create(DateOnly.MaxValue, DateOnly.MaxValue));
    }
}
