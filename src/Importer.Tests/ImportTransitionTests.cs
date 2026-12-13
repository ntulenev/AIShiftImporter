using AIShiftImporter.Models;
using Xunit;

namespace Importer.Tests;

public sealed class ImportTransitionTests
{
    [Theory]
    [InlineData(Stage.Imported)]
    [InlineData(Stage.Rejected)]
    [InlineData(Stage.Failed)]
    public void TerminalImportsCannotBeChanged(Stage stage)
    {
        Assert.Null(ImportTransition.Plan(Completion(), stage, 1, [_employee]));
        Assert.Null(ImportTransition.Plan(Correction(), stage, 1, [_employee]));
        Assert.Null(ImportTransition.Plan(ImportDecision.Reject(_job.Id), stage, 1, []));
    }

    [Fact]
    public void OnlyTheCurrentLeaseCanCompleteProcessing()
    {
        Assert.Null(ImportTransition.Plan(Completion(), Stage.Processing, 2, [_employee]));
        Assert.Null(ImportTransition.Plan(Completion(), Stage.Pending, 1, [_employee]));
        Assert.Null(ImportTransition.Plan(Correction(), Stage.Processing, 1, [_employee]));
        Assert.Null(ImportTransition.Plan(ImportDecision.Reject(_job.Id), Stage.Processing, 1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Job(_job.Id, 0, _job.File));
    }

    [Fact]
    public void WorkerSnapshotControlsBothPublicationAndAudit()
    {
        Draft[] rows = [_row];
        var job = NewJob();
        job.Trace.Append(new("Read", "1 row"));
        var decision = job.Complete(Proposal.FromCsv(rows));
        rows[0] = _row with { EmployeeId = "Other" };
        Assert.Throws<InvalidOperationException>(() => job.Trace.Append(new("Late", "After completion")));
        Assert.Throws<InvalidOperationException>(() => job.Complete(Proposal.FromCsv(rows)));

        Assert.Equal(_employee.Id, Assert.Single(decision.RequestedEmployees));
        var change = ImportTransition.Plan(decision, Stage.Processing, 1, [_employee])!;
        Assert.Equal(Stage.Imported, change.Stage);
        Assert.Equal(1, change.Count);
        Assert.Equal(_job.Id, change.Schedule!.ImportId);
        Assert.Equal(["Upload received", "Read", "PostgreSQL directory", "Imported"],
            change.Audit().Select(e => e.Action));
        Assert.Throws<InvalidOperationException>(() => change.BlockOverlap(new("Other")));
    }

    [Fact]
    public void CalendarCollisionBlocksPublicationAndPreservesAnExistingReview()
    {
        var worker = ImportTransition.Plan(Completion(), Stage.Processing, 1, [_employee])!;
        var pending = worker.BlockOverlap(_employee.Id);
        Assert.False(pending.IsConflict);
        Assert.Equal(Stage.Pending, pending.Stage);
        Assert.Null(pending.Schedule);
        Assert.Equal(0, pending.Count);
        Assert.Equal(pending.Issue, pending.Audit()[^1].Detail);

        var correction = ImportTransition.Plan(Correction(), Stage.Pending, 1, [_employee])!;
        var blocked = correction.BlockOverlap(_employee.Id);
        Assert.True(blocked.IsConflict);
        Assert.Throws<InvalidOperationException>(() => blocked.Audit());
    }

    [Fact]
    public void MissingEmployeeRequiresReviewAndCannotBeApproved()
    {
        var pending = ImportTransition.Plan(Completion(), Stage.Processing, 1, [])!;
        Assert.Equal(Stage.Pending, pending.Stage);
        Assert.Contains("E825", pending.Issue);
        Assert.True(ImportTransition.Plan(Correction(), Stage.Pending, 1, [])!.IsConflict);
        Assert.Null(ImportDecision.Approve(_job.Id, [], out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void FailureRequiresACauseAndHasNoPublishableDraft()
    {
        Assert.Throws<ArgumentException>(() => Proposal.Failure(ImportMethod.Agent, " "));
        var failure = Proposal.Failure(ImportMethod.Agent, "Timeout");
        var decision = NewJob().Complete(failure);
        Assert.Empty(decision.RequestedEmployees);
        var change = ImportTransition.Plan(decision, Stage.Processing, 1, [])!;
        Assert.Equal(Stage.Failed, change.Stage);
        Assert.Equal("Timeout", change.Audit()[^1].Detail);
        Assert.Null(change.Schedule);
    }

    private static ImportDecision Correction() => ImportDecision.Approve(_job.Id, [_row], out _)!;

    private static ImportDecision Completion() => NewJob().Complete(Proposal.FromCsv([_row]));

    private static Job NewJob() => new(_job.Id, 1, _job.File);

    private static readonly Job _job = new(Guid.NewGuid(), 1, new("source.csv", [1]));
    private static readonly Draft _row = new("E825", "2026-12-16", "20:00", "08:00");
    private static readonly Employee _employee = new(new("E825"), "Paul Morgan", "Infrastructure");
}
