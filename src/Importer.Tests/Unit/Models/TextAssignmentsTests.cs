using AIShiftImporter.Agent;
using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class TextAssignmentsTests
{
    [Theory]
    [InlineData(0, "March 3, 2027, E312 works 08:15 to 16:45")]
    [InlineData(1, NOTE)]
    public void RecoversThePhysicalLineAndRecordsBothLocations(int claimed, string quote)
    {
        var document = new RosterDocument("Staffing\r\n\r\n  " + NOTE + "  \r\n");
        var job = new Job(Guid.NewGuid(), new(1), new("staff.txt", [1]));
        var context = new RosterToolContext(document, job.Trace);
        var employee = new Employee(new("E312"), "Name", "Team");
        context.Evidence.RecordLookup([employee.Id], [employee]);
        var command = new SubmitRoster([_row], "Duty", "", [new("", [], claimed, quote)]);

        var proposal = new SubmitRosterTool().Execute(command, context);

        proposal.Outcome.Should().Be(ProposalOutcome.Candidate);
        proposal.Rows.Should().Equal(_row);
        command.Proofs[0]!.Line.Should().Be(claimed);
        job.Trace.Snapshot().Should().Contain(item => item.Action == "Source reference resolved");
        job.Trace.Snapshot().Should().Contain(item => item.Detail == "Line 3 · " + NOTE);
    }

    [Theory]
    [InlineData("Cancelled: " + NOTE)]
    [InlineData("If approved, " + NOTE)]
    [InlineData(NOTE + " Or March 4, 2027.")]
    [InlineData(NOTE + "\n" + NOTE)]
    [InlineData(NOTE + "\nE312 2027-03-04 10:00 to 18:00")]
    [InlineData("2027-03-03 E312 08:15 to 16:45 or 17:00")]
    [InlineData("2027-03-03 E312 16:45 to 08:15")]
    [InlineData("2027-03-03 E312 08:15 to 16:45 and E714")]
    public void AmbiguousOrIncompleteCoverageBlocksEvenExactCitations(string text)
    {
        var source = new RosterDocument(text);
        var command = new SubmitRoster([_row], "Duty", "", [new("", [], 1, text.Split('\n')[0])]);
        source.Supports(source.ResolveTextReferences(command)).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("E312")]
    [InlineData("March 3, 2027, E312 works 08:15 to 16:44")]
    [InlineData("E312 works 08:15 to 16:45")]
    [InlineData("On March 3, 2027, E312 works 08:15 to 16:45. Confirmed.")]
    public void RejectsUnsubstantiatedOrAlteredExcerpts(string quote)
    {
        var source = new RosterDocument(NOTE);
        var command = new SubmitRoster([_row], "Duty", "", [new("", [], 0, quote)]);
        source.Supports(source.ResolveTextReferences(command)).Should().BeFalse();
    }

    private const string NOTE = "On March 3, 2027, E312 works 08:15 to 16:45.";
    private static readonly Draft _row = new("E312", "2027-03-03", "08:15", "16:45");
}
