using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ImportTransitionTests
{
    [Fact]
    public void RejectionRetainsTheOriginalMethodAndDraftAndAppendsTheReviewOutcome()
    {
        var decision = ImportDecision.Reject(_job.Id);
        var change = ImportTransition.Plan(decision, Stage.Pending, 1, [])!;

        change.Stage.Should().Be(Stage.Rejected);
        change.Method.Should().BeNull();
        change.Rows.Should().BeNull();
        change.Schedule.Should().BeNull();
        change.Audit().Select(entry => entry.Action).Should().Equal("Operator", "Rejected");
    }

    [Fact]
    public void ManualApprovalSnapshotsTheRowsAndVerifiesEachNumberOnlyOnce()
    {
        Draft[] edits = [_row, _row with { Date = "2026-12-17" }];
        var decision = ImportDecision.Approve(_job.Id, edits, out var error);
        edits[0] = _row with { EmployeeId = "Other" };

        error.Should().BeNull();
        decision!.RequestedEmployees.Should().Equal(_employee.Id);
        var change = ImportTransition.Plan(decision, Stage.Pending, 1, [_employee])!;
        change.Method.Should().Be(ImportMethod.Manual);
        change.Rows!.Value[0].Should().Be(_row);
        change.Count.Should().Be(2);
        change.Audit().Last().Detail.Should().Be("Published 2 shifts.");
    }

    [Fact]
    public void InvalidEmployeeKeyIsRejectedBeforeADirectoryQuery()
    {
        var invalid = _row with { EmployeeId = "E825\0" };
        ImportDecision.Approve(_job.Id, [invalid], out var error).Should().BeNull();
        error.Should().Contain("employee number");
    }

    [Theory]
    [InlineData(Stage.Processing, "in_progress", false)]
    [InlineData(Stage.Pending, "failed", true)]
    [InlineData(Stage.Rejected, "failed", false)]
    [InlineData(Stage.Failed, "failed", false)]
    [InlineData(Stage.Imported, "ok", false)]
    public void ExternalStatusAndReviewEligibilityAreIndependent(Stage stage, string status, bool pending)
    {
        var import = new Import(_job.Id, "file.csv", DateTime.UnixEpoch, DateTime.UnixEpoch,
            stage, "csv", stage == Stage.Imported ? 1 : 0, null, [], []);

        import.Status.Should().Be(status);
        import.Pending.Should().Be(pending);
    }

    [Theory]
    [InlineData(Stage.Imported)]
    [InlineData(Stage.Rejected)]
    [InlineData(Stage.Failed)]
    public void TerminalImportsCannotBeChanged(Stage stage)
    {
        ImportTransition.Plan(Completion(), stage, 1, [_employee]).Should().BeNull();
        ImportTransition.Plan(Correction(), stage, 1, [_employee]).Should().BeNull();
        ImportTransition.Plan(ImportDecision.Reject(_job.Id), stage, 1, []).Should().BeNull();
    }

    [Fact]
    public void OnlyTheCurrentLeaseCanCompleteProcessing()
    {
        ImportTransition.Plan(Completion(), Stage.Processing, 2, [_employee]).Should().BeNull();
        ImportTransition.Plan(Completion(), Stage.Pending, 1, [_employee]).Should().BeNull();
        ImportTransition.Plan(Correction(), Stage.Processing, 1, [_employee]).Should().BeNull();
        ImportTransition.Plan(ImportDecision.Reject(_job.Id), Stage.Processing, 1, []).Should().BeNull();
        FluentActions.Invoking(() => new Job(_job.Id, 0, _job.File))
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
        var change = ImportTransition.Plan(decision, Stage.Processing, 1, [_employee])!;
        change.Stage.Should().Be(Stage.Imported);
        change.Count.Should().Be(1);
        change.Schedule!.ImportId.Should().Be(_job.Id);
        change.Audit().Select(e => e.Action).Should()
            .Equal("Upload received", "Read", "PostgreSQL directory", "Imported");
        FluentActions.Invoking(() => change.BlockOverlap(new("Other")))
            .Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void CalendarCollisionBlocksPublicationAndPreservesAnExistingReview()
    {
        var worker = ImportTransition.Plan(Completion(), Stage.Processing, 1, [_employee])!;
        var pending = worker.BlockOverlap(_employee.Id);
        pending.IsConflict.Should().BeFalse();
        pending.Stage.Should().Be(Stage.Pending);
        pending.Schedule.Should().BeNull();
        pending.Count.Should().Be(0);
        pending.Audit()[^1].Detail.Should().Be(pending.Issue);

        var correction = ImportTransition.Plan(Correction(), Stage.Pending, 1, [_employee])!;
        var blocked = correction.BlockOverlap(_employee.Id);
        blocked.IsConflict.Should().BeTrue();
        FluentActions.Invoking(() => blocked.Audit())
            .Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void MissingEmployeeRequiresReviewAndCannotBeApproved()
    {
        var pending = ImportTransition.Plan(Completion(), Stage.Processing, 1, [])!;
        pending.Stage.Should().Be(Stage.Pending);
        pending.Issue.Should().Contain("E825");
        ImportTransition.Plan(Correction(), Stage.Pending, 1, [])!.IsConflict.Should().BeTrue();
        ImportDecision.Approve(_job.Id, [], out var error).Should().BeNull();
        error.Should().NotBeNull();
    }

    [Fact]
    public void FailureRequiresACauseAndHasNoPublishableDraft()
    {
        FluentActions.Invoking(() => Proposal.Failure(ImportMethod.Agent, " "))
            .Should().ThrowExactly<ArgumentException>();
        var failure = Proposal.Failure(ImportMethod.Agent, "Timeout");
        var decision = NewJob().Complete(failure);
        decision.RequestedEmployees.Should().BeEmpty();
        var change = ImportTransition.Plan(decision, Stage.Processing, 1, [])!;
        change.Stage.Should().Be(Stage.Failed);
        change.Audit()[^1].Detail.Should().Be("Timeout");
        change.Schedule.Should().BeNull();
    }

    private static ImportDecision Correction() => ImportDecision.Approve(_job.Id, [_row], out _)!;

    private static ImportDecision Completion() => NewJob().Complete(Proposal.FromCsv([_row]));

    private static Job NewJob() => new(_job.Id, 1, _job.File);

    private static readonly Job _job = new(Guid.NewGuid(), 1, new("source.csv", [1]));
    private static readonly Draft _row = new("E825", "2026-12-16", "20:00", "08:00");
    private static readonly Employee _employee = new(new("E825"), "Paul Morgan", "Infrastructure");
}
