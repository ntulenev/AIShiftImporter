using FluentAssertions;
using Xunit;

namespace Importer.Tests.Benchmark;

[Trait("Category", "Unit")]
public sealed class BenchmarkBudgetTests
{
    [Fact]
    public void ChargesCachedInputOnceAndStopsBeforeAnOversizedRequest()
    {
        BenchmarkBudget.Price(2000, 1000, 1000).Should().Be(0.005325m);
        var budget = new BenchmarkBudget();
        budget.Reconcile(new("model", "completed", "tool", "{}", 97000, 0, 1000, 98000));
        budget.Check(100, 800);
        FluentActions.Invoking(() => budget.Check(100, 1000)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => budget.Reconcile(new("model", "completed", "", "", 1, 2, 1, 2)))
            .Should().Throw<InvalidDataException>();
    }
}
