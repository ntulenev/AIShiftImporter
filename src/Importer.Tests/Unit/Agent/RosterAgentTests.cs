using System.Collections.Immutable;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.Models;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class RosterAgentTests
{
    [Fact]
    public async Task LoopAccountsBeforeDispatchAndStopsOnTheFirstFinalResultAsync()
    {
        var sessions = new Mock<IRosterSessionFactory>(MockBehavior.Strict);
        var usage = new Mock<IModelUsageRecorder>(MockBehavior.Strict);
        var tools = new Mock<IRosterToolDispatcher>(MockBehavior.Strict);
        var sequence = new MockSequence();
        var source = new RosterDocument("E104");
        var step = new ModelStep(new RequestReview("Check"), "Review", new(4, 2, 6));
        var review = Proposal.Review(ImportMethod.Agent, "Check");
        var ct = CancellationToken.None;
        _documents.InSequence(sequence).Setup(d => d.Open(_job.File, _job.Trace, ct)).Returns(source);
        sessions.InSequence(sequence).Setup(s => s.Start(source)).Returns(_session.Object);
        _session.InSequence(sequence).Setup(s => s.NextAsync(ct)).ReturnsAsync(step);
        usage.InSequence(sequence).Setup(u => u.RecordAsync(_job, new TurnNumber(1), step))
            .Returns(Task.CompletedTask);
        tools.InSequence(sequence).Setup(t => t.ExecuteAsync(step,
            It.Is<RosterToolContext>(c => c.Source == source && c.History == _job.Trace), _session.Object, ct))
            .ReturnsAsync(ToolResult.Finish(review));
        var agent = new RosterAgent(_documents.Object, sessions.Object,
            Options.Create(new AgentLoopOptions(MODEL, 3)), tools.Object, usage.Object, new ModelGuard());

        var result = await agent.ExtractAsync(_job, ct);

        result.Should().BeSameAs(review);
        _session.Verify(s => s.NextAsync(ct), Times.Once);
        usage.Verify(u => u.RecordAsync(_job, new TurnNumber(1), step), Times.Once);
    }

    [Fact]
    public async Task VerifiedLookupPrecedesSubmissionAndEachStepIsChargedOnceAsync()
    {
        var employee = new Employee(new("E104"), "Anna", "Support");
        var row = new Draft("E104", "2026-12-19", "20:00", "08:00");
        var sequence = new MockSequence();
        var lookup = new ModelStep(new LookupEmployees([employee.Id]), "Check employee", new(4, 2, null));
        var submit = new ModelStep(new SubmitRoster([row], "Original note", "",
            [new("", [], 1, "E104 2026-12-19 20:00 to 08:00")]), "Submit", new(null, null, 8));
        var agent = ForText("E104 2026-12-19 20:00 to 08:00");
        _session.InSequence(sequence).Setup(s => s.NextAsync(CancellationToken.None)).ReturnsAsync(lookup);
        ExpectUsage(sequence, 1, lookup.Tokens);
        _directory.InSequence(sequence).Setup(d => d.LookupAsync(
            It.Is<IReadOnlyCollection<EmployeeNumber>>(ids => ids.Single() == employee.Id), CancellationToken.None))
            .ReturnsAsync(ImmutableArray.Create(employee));
        _session.InSequence(sequence).Setup(s => s.ReportEmployees(
            It.Is<IEnumerable<EmployeeNumber>>(ids => ids.Single() == employee.Id),
            It.Is<IEnumerable<EmployeeNumber>>(ids => !ids.Any())));
        _session.InSequence(sequence).Setup(s => s.NextAsync(CancellationToken.None)).ReturnsAsync(submit);
        ExpectUsage(sequence, 2, submit.Tokens);

        var result = await agent.ExtractAsync(_job, CancellationToken.None);

        result.Issue.Should().BeNull();
        result.Rows.Should().Equal(row);
        _job.Trace.Snapshot().Should().Contain(entry => entry.Detail == "E104 — Anna");
        _ledger.Verify(l => l.RecordAsync(It.IsAny<TokenUsage>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        _session.Verify(s => s.NextAsync(CancellationToken.None), Times.Exactly(2));
    }

    [Fact]
    public async Task SheetRequestOnPlainTextStopsWithoutExecutingTheToolAsync()
    {
        var agent = ForText("E104");
        var step = new ModelStep(new ReadSheet("Legend"), "Read", new(1, 2, 3));
        _session.Setup(s => s.NextAsync(CancellationToken.None)).ReturnsAsync(step);
        ExpectUsage(new MockSequence(), 1, step.Tokens);

        var result = await agent.ExtractAsync(_job, CancellationToken.None);

        result.Issue.Should().Contain("Unexpected tool");
        result.Rows.Should().BeEmpty();
        _directory.VerifyNoOtherCalls();
        _ledger.Verify(l => l.RecordAsync(It.IsAny<TokenUsage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CompletedResponseIsChargedEvenIfDeadlineExpiresBeforeAccountingAsync()
    {
        using var deadline = new CancellationTokenSource();
        var agent = ForText("Unclear note", deadline.Token);
        var step = new ModelStep(new RequestReview("No employee number."), "Review", new(null, null, null));
        _session.Setup(s => s.NextAsync(deadline.Token)).Callback(deadline.Cancel).ReturnsAsync(step);
        var expected = new TokenUsage(_job.Id, _job.Attempt, new(1), MODEL, step.Tokens);
        _ledger.Setup(l => l.RecordAsync(expected, It.Is<CancellationToken>(ct =>
            ct.CanBeCanceled && !ct.IsCancellationRequested && ct != deadline.Token))).Returns(Task.CompletedTask);

        var result = await agent.ExtractAsync(_job, deadline.Token);

        result.Issue.Should().Be("No employee number.");
        _job.Trace.Snapshot().Last().Detail.Should().Contain("Unreported");
        _ledger.VerifyAll();
    }

    [Fact]
    public async Task ImageUsesDetectedMediaTypeAndNeverInventsDirectoryMatchesAsync()
    {
        var file = new Upload("night.png", [1]);
        var job = new Job(Guid.NewGuid(), new(1), file);
        _documents.Setup(d => d.Open(file, job.Trace, CancellationToken.None))
            .Returns(new RosterDocument(file, "image/png"));
        _model.Setup(m => m.FromImage(file, "image/png")).Returns(_session.Object);
        var row = new Draft("E104", "2026-12-19", "20:00", "08:00");
        var step = new ModelStep(new SubmitRoster([row], "Photo", ""), "Submit", new(3, 1, 4));
        _session.Setup(s => s.NextAsync(CancellationToken.None)).ReturnsAsync(step);
        _ledger.Setup(l => l.RecordAsync(new TokenUsage(job.Id, new(1), new(1), MODEL, step.Tokens),
            It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var result = await CreateAgent().ExtractAsync(job, CancellationToken.None);

        result.Issue.Should().Contain("Employee IDs differ");
        _ledger.VerifyAll();
        _directory.VerifyNoOtherCalls();
    }

    private void ExpectUsage(MockSequence sequence, int turn, TokenCounts tokens)
    {
        var expected = new TokenUsage(_job.Id, _job.Attempt, new(turn), MODEL, tokens);
        _ledger.InSequence(sequence).Setup(l => l.RecordAsync(expected, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private IRosterAgent ForText(string text, CancellationToken ct = default)
    {
        _documents.Setup(d => d.Open(_job.File, _job.Trace, ct)).Returns(new RosterDocument(text));
        _model.Setup(m => m.FromText(text)).Returns(_session.Object);
        return CreateAgent();
    }

    private IRosterAgent CreateAgent() => AgentFixture.Create(_documents.Object, _model.Object,
        Options.Create(new AgentLoopOptions(MODEL, 2)), _directory.Object, _ledger.Object);

    private const string MODEL = "test-model";
    private readonly Job _job = new(Guid.NewGuid(), new(2), new("note.txt", "E104"u8));
    private readonly Mock<IRosterDocumentReader> _documents = new(MockBehavior.Strict);
    private readonly Mock<IRosterModel> _model = new(MockBehavior.Strict);
    private readonly Mock<IRosterSession> _session = new(MockBehavior.Strict);
    private readonly Mock<IEmployeeDirectory> _directory = new(MockBehavior.Strict);
    private readonly Mock<ITokenLedger> _ledger = new(MockBehavior.Strict);
}
