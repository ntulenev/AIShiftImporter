using AIShiftImporter.Abstractions;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using FluentAssertions;
using Moq;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ImportReviewServiceTests
{
    [Fact]
    public async Task EmptyApprovalCannotReachThePublisherAsync()
    {
        var service = new ImportReviewService(_publisher.Object);
        var result = await service.ReviewAsync(ReviewCommand.Approval(Guid.NewGuid(), []), CancellationToken.None);

        result.Outcome.Should().Be(ReviewOutcome.Invalid);
        result.Issue.Should().NotBeNullOrWhiteSpace();
        _publisher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RejectionPreservesThePublicationConflictAsync()
    {
        var id = Guid.NewGuid();
        var ct = CancellationToken.None;
        var service = new ImportReviewService(_publisher.Object);
        _publisher.Setup(p => p.FinishAsync(It.Is<ImportDecision>(d => d.Id == id && d.RequestedEmployees.IsEmpty), ct))
            .ReturnsAsync(PublicationResult.Conflict("Already resolved."));

        var result = await service.ReviewAsync(ReviewCommand.Rejection(id), ct);

        result.Outcome.Should().Be(ReviewOutcome.Conflict);
        result.Issue.Should().Be("Already resolved.");
        _publisher.VerifyAll();
    }

    private readonly Mock<IImportPublisher> _publisher = new(MockBehavior.Strict);
}
