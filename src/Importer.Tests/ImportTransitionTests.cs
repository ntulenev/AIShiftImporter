using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ImportTransitionTests
{
    [Fact]
    public void IncompleteRowsRemainEditableAndHistoricalMethodsRoundTrip()
    {
        new Draft(null, null, null, null).Should().Be(new Draft("", "", "", ""));
        ImportMethod.FromStorage("agent").Should().BeSameAs(ImportMethod.Agent);
        ImportMethod.FromStorage("").Should().BeSameAs(ImportMethod.Queued);
        ImportMethod.FromStorage("legacy").Code.Should().Be("legacy");
        FluentActions.Invoking(() => ImportMethod.FromStorage("bad\0code")).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AStaleLeaseCarriesAConflictReasonWithoutAChange()
    {
        var plan = ImportTransition.Plan(Completion(), Stage.Processing, null, [_employee]);
        plan.CanApply.Should().BeFalse();
        plan.Change.Should().BeNull();
        plan.Issue.Should().NotBeNullOrWhiteSpace();
        var conflict = PublicationResult.Conflict(plan.Issue!);
        conflict.Succeeded.Should().BeFalse();
        conflict.Issue.Should().Be(plan.Issue);
        PublicationResult.Committed.Succeeded.Should().BeTrue();
        PublicationResult.Committed.Issue.Should().BeNull();
    }

    [Fact]
    public void ReaderOutcomesMakeReviewAndTechnicalFailureExplicit()
    {
        Proposal.FromCsv([_row]).Outcome.Should().Be(ProposalOutcome.Candidate);
        Proposal.Review(ImportMethod.Agent, "Check").Outcome.Should().Be(ProposalOutcome.Review);
        var failure = Proposal.Failure(ImportMethod.Agent, "Timeout");
        failure.Outcome.Should().Be(ProposalOutcome.Failure);
        failure.Rows.Should().BeEmpty();
        FluentActions.Invoking(() => PublicationResult.Conflict(" ")).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void RejectionRetainsTheOriginalMethodAndDraftAndAppendsTheReviewOutcome()
    {
        var decision = ImportDecision.Reject(_job.Id);
        var change = ImportTransition.Plan(decision, Stage.Pending, new(1), []).Change!;

        change.Stage.Should().Be(Stage.Rejected);
        change.Method.Should().BeNull();
        change.Rows.Should().BeNull();
        change.Schedule.Should().BeNull();
        change.CommittedTrace().Select(entry => entry.Action).Should().Equal("Operator");
    }

    [Fact]
    public void ManualApprovalSnapshotsTheRowsAndVerifiesEachNumberOnlyOnce()
    {
        Draft[] edits = [_row, _row with { Date = "2026-12-17" }];
        var result = ImportDecision.Approve(_job.Id, edits);
        edits[0] = _row with { EmployeeId = "Other" };

        result.IsValid.Should().BeTrue();
        var decision = result.Decision!;
        decision.RequestedEmployees.Should().Equal(_employee.Id);
        var change = ImportTransition.Plan(decision, Stage.Pending, new(1), [_employee]).Change!;
        change.Method.Should().Be(ImportMethod.Manual);
        change.Rows!.Value[0].Should().Be(_row);
        change.Count.Should().Be(2);
        change.Directory.Should().Be(new DirectoryCheck(1, 1));
    }

    [Fact]
    public void InvalidEmployeeKeyIsRejectedBeforeADirectoryQuery()
    {
        var invalid = _row with { EmployeeId = "E825\0" };
        var review = ImportDecision.Approve(_job.Id, [invalid]);
        review.IsValid.Should().BeFalse();
        review.Issue.Should().Contain("employee number");
    }

    [Theory]
    [InlineData(Stage.Imported)]
    [InlineData(Stage.Rejected)]
    [InlineData(Stage.Failed)]
    public void TerminalImportsCannotBeChanged(Stage stage)
    {
        ImportTransition.Plan(Completion(), stage, new(1), [_employee]).CanApply.Should().BeFalse();
        ImportTransition.Plan(Correction(), stage, new(1), [_employee]).CanApply.Should().BeFalse();
        ImportTransition.Plan(ImportDecision.Reject(_job.Id), stage, new(1), []).CanApply.Should().BeFalse();
    }

    [Fact]
    public void OnlyTheCurrentLeaseCanCompleteProcessing()
    {
        ImportTransition.Plan(Completion(), Stage.Processing, new(2), [_employee]).CanApply.Should().BeFalse();
        ImportTransition.Plan(Completion(), Stage.Pending, new(1), [_employee]).CanApply.Should().BeFalse();
        ImportTransition.Plan(Correction(), Stage.Processing, new(1), [_employee]).CanApply.Should().BeFalse();
        ImportTransition.Plan(ImportDecision.Reject(_job.Id), Stage.Processing, new(1), []).CanApply.Should().BeFalse();
        FluentActions.Invoking(() => new Job(_job.Id, new(0), _job.File))
            .Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void WorkerSnapshotControlsBothPublicationAndAudit()
    {
        Draft[] rows = [_row];
        var job = NewJob();
        job.Trace.Append(new("Read", "1 row"));
        var decision = job.Complete(Proposal.FromCsv(rows));
        rows[0] = _row with { EmployeeId = "Other" };
        FluentActions.Invoking(() => job.Trace.Append(new("Late", "After completion")))
            .Should().ThrowExactly<InvalidOperationException>();
        FluentActions.Invoking(() => job.Complete(Proposal.FromCsv(rows)))
            .Should().ThrowExactly<InvalidOperationException>();

        decision.RequestedEmployees.Should().ContainSingle().Which.Should().Be(_employee.Id);
        var change = ImportTransition.Plan(decision, Stage.Processing, new(1), [_employee]).Change!;
        change.Stage.Should().Be(Stage.Imported);
        change.Count.Should().Be(1);
        change.Schedule!.ImportId.Should().Be(_job.Id);
        change.CommittedTrace().Select(e => e.Action).Should().Equal("Upload received", "Read");
        change.Directory.Should().Be(new DirectoryCheck(1, 1));
        FluentActions.Invoking(() => change.BlockOverlap(new("Other")))
            .Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void CalendarCollisionBlocksPublicationAndPreservesAnExistingReview()
    {
        var worker = ImportTransition.Plan(Completion(), Stage.Processing, new(1), [_employee]).Change!;
        var pending = worker.BlockOverlap(_employee.Id);
        pending.IsConflict.Should().BeFalse();
        pending.Stage.Should().Be(Stage.Pending);
        pending.Schedule.Should().BeNull();
        pending.Count.Should().Be(0);
        pending.Issue.Should().NotBeNullOrWhiteSpace();

        var correction = ImportTransition.Plan(Correction(), Stage.Pending, new(1), [_employee]).Change!;
        var blocked = correction.BlockOverlap(_employee.Id);
        blocked.IsConflict.Should().BeTrue();
        FluentActions.Invoking(() => blocked.CommittedTrace())
            .Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void MissingEmployeeRequiresReviewAndCannotBeApproved()
    {
        var pending = ImportTransition.Plan(Completion(), Stage.Processing, new(1), []).Change!;
        pending.Stage.Should().Be(Stage.Pending);
        pending.Issue.Should().Contain("E825");
        ImportTransition.Plan(Correction(), Stage.Pending, new(1), []).Change!.IsConflict.Should().BeTrue();
        var review = ImportDecision.Approve(_job.Id, []);
        review.IsValid.Should().BeFalse();
        review.Issue.Should().NotBeNull();
    }

    [Fact]
    public void FailureRequiresACauseAndHasNoPublishableDraft()
    {
        FluentActions.Invoking(() => Proposal.Failure(ImportMethod.Agent, " "))
            .Should().ThrowExactly<ArgumentException>();
        var failure = Proposal.Failure(ImportMethod.Agent, "Timeout");
        var decision = NewJob().Complete(failure);
        decision.RequestedEmployees.Should().BeEmpty();
        var change = ImportTransition.Plan(decision, Stage.Processing, new(1), []).Change!;
        change.Stage.Should().Be(Stage.Failed);
        change.Issue.Should().Be("Timeout");
        change.Schedule.Should().BeNull();
    }

    private static ImportDecision Correction() => ImportDecision.Approve(_job.Id, [_row]).Decision!;

    private static ImportDecision Completion() => NewJob().Complete(Proposal.FromCsv([_row]));

    private static Job NewJob() => new(_job.Id, new(1), _job.File);

    private static readonly Job _job = new(Guid.NewGuid(), new(1), new("source.csv", [1]));
    private static readonly Draft _row = new("E825", "2026-12-16", "20:00", "08:00");
    private static readonly Employee _employee = new(new("E825"), "Paul Morgan", "Infrastructure");
}
