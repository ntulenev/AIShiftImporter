using AIShiftImporter.Abstractions;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ImportProcessorTests
{
    [Theory]
    [InlineData(ProcessingFault.Directory, "Employee lookup failed.")]
    [InlineData(ProcessingFault.Accounting, "Token usage could not be saved.")]
    [InlineData(ProcessingFault.ModelResponse, "Invalid model response.")]
    public async Task AdapterFailuresKeepTheirOriginAsync(ProcessingFault fault, string issue)
    {
        var job = CreateJob(1);
        _reader.Setup(r => r.ReadAsync(job, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ProcessingException(fault, new TimeoutException("private data")));

        var result = await ProcessAsync(job, []);

        result.Issue.Should().Be(issue);
        result.Stage.Should().Be(Stage.Failed);
        _logger.Entries.Single().Message.Should().NotContain("private data");
    }

    [Fact]
    public async Task InternalErrorsAreNotAttributedToTheModelAsync()
    {
        var job = CreateJob(1);
        _reader.Setup(r => r.ReadAsync(job, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("private data"));

        var result = await ProcessAsync(job, []);

        result.Method.Should().Be(ImportMethod.Worker);
        result.Issue.Should().Be("Import processing failed.");
    }

    [Fact]
    public async Task LastAllowedAttemptCanStillPublishAsync()
    {
        var job = CreateJob(3);
        var employee = new Employee(new("E104"), "Anna", "Support");
        var proposal = Proposal.FromCsv([new("E104", "2026-12-16", "20:00", "08:00")]);
        _reader.Setup(r => r.ReadAsync(job, It.Is<CancellationToken>(ct => ct.CanBeCanceled)))
            .ReturnsAsync(proposal);

        var result = await ProcessAsync(job, [employee]);

        result.Stage.Should().Be(Stage.Imported);
        result.Schedule!.Shifts.Should().ContainSingle().Which.EmployeeId.Should().Be(employee.Id);
        result.Method.Should().Be(ImportMethod.Csv);
        _reader.Verify(r => r.ReadAsync(job, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExhaustedLeaseFailsWithoutReadingOrCallingTheModelAsync()
    {
        var job = CreateJob(4);

        var result = await ProcessAsync(job, []);

        result.Stage.Should().Be(Stage.Failed);
        result.Method.Should().Be(ImportMethod.Worker);
        result.Count.Should().Be(0);
        result.Issue.Should().Contain("interrupted attempts");
        _reader.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvalidInputGoesToReviewWithoutPublishingAsync()
    {
        var job = CreateJob(1);
        var error = new InvalidDataException();
        _reader.Setup(r => r.ReadAsync(job, It.IsAny<CancellationToken>())).ThrowsAsync(error);

        var result = await ProcessAsync(job, []);

        result.Stage.Should().Be(Stage.Pending);
        result.Method.Should().Be(ImportMethod.File);
        result.Schedule.Should().BeNull();
        result.Audit().Last().Detail.Should().Contain("file format");
        _logger.Entries.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, "Processing timed out.")]
    [InlineData(false, "Model request failed.")]
    public async Task DistinguishesProcessingDeadlineFromModelFailureAsync(bool timeout, string reason)
    {
        var job = CreateJob(1);
        _reader.Setup(r => r.ReadAsync(job, It.IsAny<CancellationToken>()))
            .Returns((IProcessingAttempt _, CancellationToken deadline) =>
            {
                if (timeout)
                {
                    _timeout.Cancel();
                    return Task.FromCanceled<Proposal>(deadline);
                }

                return Task.FromException<Proposal>(new HttpRequestException("Provider diagnostics"));
            });

        var result = await ProcessAsync(job, []);

        result.Stage.Should().Be(Stage.Failed);
        result.Method.Should().Be(timeout ? ImportMethod.Worker : ImportMethod.Agent);
        result.Issue.Should().Be(reason);
        result.Audit().Should().NotContain(e => e.Detail.Contains("Provider diagnostics"));
        var warning = _logger.Entries.Should().ContainSingle().Which;
        warning.Level.Should().Be(LogLevel.Warning);
        warning.Message.Should().Contain(job.Id.ToString()).And.NotContain("Provider diagnostics");
    }

    [Fact]
    public async Task HostShutdownLeavesTheLeaseAvailableForRecoveryAsync()
    {
        using var shutdown = new CancellationTokenSource();
        var job = CreateJob(1);
        _clock.Setup(c => c.StartTimeout()).Returns(_timeout);
        _reader.Setup(r => r.ReadAsync(job, It.IsAny<CancellationToken>()))
            .Returns((IProcessingAttempt _, CancellationToken deadline) =>
            {
                shutdown.Cancel();
                return Task.FromCanceled<Proposal>(deadline);
            });
        var processor = CreateProcessor();

        var process = () => processor.ProcessAsync(job, shutdown.Token);

        await process.Should().ThrowAsync<OperationCanceledException>();
        _publisher.VerifyNoOtherCalls();
        _logger.Entries.Should().BeEmpty();
    }

    private async Task<ImportTransition> ProcessAsync(Job job, IReadOnlyCollection<Employee> staff)
    {
        using var shutdown = new CancellationTokenSource();
        _clock.Setup(c => c.StartTimeout()).Returns(_timeout);
        ImportDecision? decision = null;
        _publisher.Setup(p => p.FinishAsync(It.IsAny<ImportDecision>(), shutdown.Token))
            .Callback<ImportDecision, CancellationToken>((value, _) => decision = value)
            .ReturnsAsync(PublicationResult.Committed);

        await CreateProcessor().ProcessAsync(job, shutdown.Token);

        _publisher.Verify(p => p.FinishAsync(It.IsAny<ImportDecision>(), shutdown.Token), Times.Once);
        decision.Should().NotBeNull();
        decision!.Id.Should().Be(job.Id);
        return ImportTransition.Plan(decision, Stage.Processing, job.Attempt, staff).Change
            .Should().BeOfType<ImportTransition>().Which;
    }

    private ImportProcessor CreateProcessor() => new(_reader.Object, _publisher.Object, _clock.Object, _logger);

    private static Job CreateJob(int attempt) => new(Guid.NewGuid(), new(attempt), new("note.txt", "E104"u8));

    private readonly Mock<IRosterReader> _reader = new(MockBehavior.Strict);
    private readonly Mock<IImportPublisher> _publisher = new(MockBehavior.Strict);
    private readonly Mock<IProcessingTimeout> _clock = new(MockBehavior.Strict);
    private readonly TestLogger<ImportProcessor> _logger = new();
    private readonly CancellationTokenSource _timeout = new();
}
