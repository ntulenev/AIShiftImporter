using AIShiftImporter.Models;
using AIShiftImporter.Persistence;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ImportHistoryFormatterTests
{
    [Fact]
    public void PublicationPreservesHistoricalLabelsAndStepOrder()
    {
        var job = new Job(Guid.NewGuid(), new(1), new Upload("shift.csv", "test"u8));
        var decision = job.Complete(Proposal.FromCsv([new("E104", "2026-12-07", "08:00", "16:00")]));
        var staff = new Employee(new("E104"), "Anna", "Support");
        var change = ImportTransition.Plan(decision, Stage.Processing, job.Attempt, [staff]).Change!;

        var history = ImportHistoryFormatter.Format(change);

        history.Select(entry => entry.Action).Should().Equal("Upload received", "PostgreSQL directory", "Imported");
        history[1].Detail.Should().Be("Matched 1 of 1 employees.");
        history[2].Detail.Should().Be("Published one shift.");
    }
}
