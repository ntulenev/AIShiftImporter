using AIShiftImporter.Abstractions;
using AIShiftImporter.Hosting;
using AIShiftImporter.Models;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ImportWorkerTests
{
    [Fact]
    public async Task QueueFailureWaitsBeforeRetryAndTheNextLeaseGetsItsOwnScopeAsync()
    {
        var job = new Job(Guid.NewGuid(), new(1), new("note.txt", "E104"u8));
        var queue = new Mock<IJobClaimer>(MockBehavior.Strict);
        var clock = new Mock<IPollDelay>(MockBehavior.Strict);
        var scopes = new Mock<IServiceScopeFactory>(MockBehavior.Strict);
        var scope = new Mock<IServiceScope>(MockBehavior.Strict);
        var provider = new Mock<IServiceProvider>(MockBehavior.Strict);
        var processor = new Mock<IImportProcessor>(MockBehavior.Strict);
        var logger = new TestLogger<ImportWorker>();
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sequence = new MockSequence();
        queue.InSequence(sequence).Setup(q => q.ClaimAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Temporary outage"));
        clock.InSequence(sequence).Setup(c => c.WaitForPollAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        queue.InSequence(sequence).Setup(q => q.ClaimAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new ClaimedJob(job, null, TimeSpan.Zero));
        scopes.InSequence(sequence).Setup(s => s.CreateScope()).Returns(scope.Object);
        scope.SetupGet(s => s.ServiceProvider).Returns(provider.Object);
        provider.Setup(p => p.GetService(typeof(IImportProcessor))).Returns(processor.Object);
        processor.InSequence(sequence).Setup(p => p.ProcessAsync(job, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        scope.InSequence(sequence).Setup(s => s.Dispose());
        queue.InSequence(sequence).Setup(q => q.ClaimAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ClaimedJob?)null);
        clock.InSequence(sequence).Setup(c => c.WaitForPollAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken shutdown) =>
            {
                idle.SetResult();
                return Task.Delay(Timeout.InfiniteTimeSpan, shutdown);
            });
        using var worker = new ImportWorker(queue.Object, scopes.Object, clock.Object, logger);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        await worker.StartAsync(deadline.Token);
        try
        {
            await idle.Task.WaitAsync(deadline.Token);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        logger.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Error);
        processor.Verify(p => p.ProcessAsync(job, It.IsAny<CancellationToken>()), Times.Once);
        scope.Verify(s => s.Dispose(), Times.Once);
        queue.Verify(q => q.ClaimAsync(It.IsAny<CancellationToken>()), Times.Exactly(3));
        clock.Verify(c => c.WaitForPollAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}
