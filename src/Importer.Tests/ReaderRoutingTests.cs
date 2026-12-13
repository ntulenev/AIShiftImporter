using AIShiftImporter.Abstractions;
using AIShiftImporter.Documents;
using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using FluentAssertions;
using Moq;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ReaderRoutingTests
{
    [Fact]
    public async Task ParserOwnsRecognitionEvenForAnUnfamiliarExtensionAsync()
    {
        var job = new Job(Guid.NewGuid(), new(1), new("partner.dat", [1]));
        var parser = new Mock<IStructuredRosterParser>(MockBehavior.Strict);
        var agent = new Mock<IRosterAgent>(MockBehavior.Strict);
        var review = Proposal.Review(ImportMethod.Csv, "Check column three.");
        parser.Setup(p => p.TryParse(job.File, job.Trace, CancellationToken.None)).Returns(review);

        var result = await new RosterReader(parser.Object, agent.Object).ReadAsync(job, CancellationToken.None);

        result.Should().BeSameAs(review);
        parser.Verify(p => p.TryParse(job.File, job.Trace, CancellationToken.None), Times.Once);
        agent.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UnrecognizedFormatFallsBackExactlyOnceAsync()
    {
        var job = new Job(Guid.NewGuid(), new(1), new("partner.csv", [1]));
        var parser = new Mock<IStructuredRosterParser>(MockBehavior.Strict);
        var agent = new Mock<IRosterAgent>(MockBehavior.Strict);
        var sequence = new MockSequence();
        parser.InSequence(sequence).Setup(p => p.TryParse(job.File, job.Trace, CancellationToken.None))
            .Returns((Proposal?)null);
        agent.InSequence(sequence).Setup(a => a.ExtractAsync(job, CancellationToken.None))
            .ReturnsAsync(Proposal.Review(ImportMethod.Agent, "Check the note."));

        var result = await new RosterReader(parser.Object, agent.Object).ReadAsync(job, CancellationToken.None);

        result.Method.Should().Be(ImportMethod.Agent);
        parser.Verify(p => p.TryParse(job.File, job.Trace, CancellationToken.None), Times.Once);
        agent.Verify(a => a.ExtractAsync(job, CancellationToken.None), Times.Once);
    }

    [Fact]
    public void CsvDistinguishesUnrecognizedHeadersFromBadData()
    {
        var parser = new CsvRosterParser();
        var unknown = new Upload("matrix.csv", "employee,mon,tue"u8);
        var invalid = new Upload("shifts.CSV", "employee_id,shift_date,start_time,end_time\nE104,?"u8);
        var job = new Job(Guid.NewGuid(), new(1), invalid);
        parser.TryParse(unknown, job.Trace, CancellationToken.None).Should().BeNull();
        job.Trace.Snapshot().Should().ContainSingle();
        var proposal = parser.TryParse(invalid, job.Trace, CancellationToken.None);
        proposal.Should().NotBeNull();
        proposal!.Issue.Should().Contain("line 2");
        proposal.Rows.Should().BeEmpty();
    }

    [Fact]
    public void InvalidImagesCannotFallThroughToText()
    {
        var reader = new RosterDocumentReader([new ImageFormat(), new TextFormat()]);
        var job = new Job(Guid.NewGuid(), new(1), new("photo.jpg", "plain text"u8));
        FluentActions.Invoking(() => reader.Open(job.File, job.Trace, CancellationToken.None))
            .Should().ThrowExactly<InvalidDataException>();
        job.Trace.Snapshot().Should().ContainSingle();
        var image = new Upload("photo.JPEG", [255, 216, 255, 1]);
        var document = reader.Open(image, job.Trace, CancellationToken.None);
        document.MediaType.Should().Be("image/jpeg");
        document.Image.Should().BeSameAs(image);
    }
}
