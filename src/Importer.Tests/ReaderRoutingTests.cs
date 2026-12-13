using AIShiftImporter.Logic;
using AIShiftImporter.Models;
using Xunit;

namespace Importer.Tests;

public sealed class ReaderRoutingTests
{
    [Fact]
    public async Task ParserOwnsRecognitionEvenForAnUnfamiliarExtensionAsync()
    {
        var job = new Job(Guid.NewGuid(), 1, new("partner.dat", [1]));
        var stub = new ReaderStub { DirectResult = Proposal.Review(ImportMethod.Csv, "Check column three.") };
        var result = await new RosterReader(stub, stub).ReadAsync(job, CancellationToken.None);
        Assert.Same(stub.DirectResult, result);
        Assert.Equal(["Parser"], stub.Calls);
    }

    [Fact]
    public async Task UnrecognizedFormatFallsBackExactlyOnceAsync()
    {
        var stub = new ReaderStub();
        var job = new Job(Guid.NewGuid(), 1, new("partner.csv", [1]));
        var result = await new RosterReader(stub, stub).ReadAsync(job, CancellationToken.None);
        Assert.Equal(ImportMethod.Agent, result.Method);
        Assert.Equal(["Parser", "Agent"], stub.Calls);
    }

    [Fact]
    public void CsvDistinguishesUnrecognizedHeadersFromBadData()
    {
        var parser = new CsvRosterParser();
        var unknown = new Upload("matrix.csv", "employee,mon,tue"u8);
        var invalid = new Upload("shifts.CSV", "employee_id,shift_date,start_time,end_time\nE104,?"u8);
        var job = new Job(Guid.NewGuid(), 1, invalid);
        Assert.Null(parser.TryParse(unknown, job.Trace, CancellationToken.None));
        Assert.Single(job.Trace.Snapshot());
        var proposal = parser.TryParse(invalid, job.Trace, CancellationToken.None);
        Assert.NotNull(proposal);
        Assert.Contains("line 2", proposal.Issue);
        Assert.Empty(proposal.Rows);
    }

    [Fact]
    public void InvalidImagesCannotFallThroughToText()
    {
        var reader = new RosterDocumentReader([new ImageFormat(), new TextFormat()]);
        var job = new Job(Guid.NewGuid(), 1, new("photo.jpg", "plain text"u8));
        Assert.Throws<InvalidDataException>(() => reader.Open(job.File, job.Trace, CancellationToken.None));
        Assert.Single(job.Trace.Snapshot());
        var image = new Upload("photo.JPEG", [255, 216, 255, 1]);
        var document = reader.Open(image, job.Trace, CancellationToken.None);
        Assert.Equal("image/jpeg", document.MediaType);
        Assert.Same(image, document.Image);
    }
}
