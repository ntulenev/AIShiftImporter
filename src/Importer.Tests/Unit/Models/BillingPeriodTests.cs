using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class BillingPeriodTests
{
    [Fact]
    public void FullLeapYearFitsButOneExtraDayDoesNot()
    {
        var first = new DateOnly(2024, 1, 1);
        var last = new DateOnly(2024, 12, 31);

        var period = BillingPeriod.Create(first, last).Should().BeOfType<BillingPeriod>().Which;
        period.From.Should().Be(first);
        period.To.Should().Be(last);
        BillingPeriod.Create(first, last.AddDays(1)).Should().BeNull();
    }

    [Fact]
    public void ReversedDatesAndPostgresInfinityAreRejected()
    {
        var day = new DateOnly(2026, 12, 1);
        BillingPeriod.Create(day, day.AddDays(-1)).Should().BeNull();
        BillingPeriod.Create(DateOnly.MinValue, DateOnly.MinValue).Should().BeNull();
        BillingPeriod.Create(DateOnly.MaxValue, DateOnly.MaxValue).Should().BeNull();
    }
}
