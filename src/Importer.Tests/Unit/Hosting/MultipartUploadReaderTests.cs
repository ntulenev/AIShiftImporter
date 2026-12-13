using AIShiftImporter.Routing;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class MultipartUploadReaderTests
{
    [Fact]
    public async Task ValidFormKeepsOnlyTheBaseNameAndReadsTheExactBytesAsync()
    {
        byte[] content = [1, 0, 3];
        using var stream = new MemoryStream(content);
        var request = Form(new FormFile(stream, 0, content.Length, "file", "reports/Night.CSV"));

        var result = await _reader.ReadAsync(request, CancellationToken.None);

        result.Error.Should().BeNull();
        result.File!.Name.Should().Be("Night.CSV");
        result.File.Content.ToArray().Should().Equal(content);
    }

    [Theory]
    [InlineData("other", false)]
    [InlineData("file", true)]
    public async Task MissingOrAmbiguousFileFieldReturnsOnlyAFormErrorAsync(string field, bool duplicate)
    {
        using var stream = new MemoryStream([1]);
        var file = new FormFile(stream, 0, 1, field, "shifts.csv");
        var request = duplicate ? Form(file, file) : Form(file);

        var result = await _reader.ReadAsync(request, CancellationToken.None);

        result.File.Should().BeNull();
        result.Error.Should().Be("Select one nonempty file up to 4 MiB.");
    }

    [Fact]
    public async Task CrossSiteRequestIsRejectedBeforeReadingAnyAttachmentAsync()
    {
        var request = Form();
        request.Headers["Sec-Fetch-Site"] = "cross-site";

        var result = await _reader.ReadAsync(request, CancellationToken.None);

        result.File.Should().BeNull();
        result.Error.Should().Be("Send multipart/form-data with a file field.");
    }

    private static HttpRequest Form(params IFormFile[] files)
    {
        var request = new DefaultHttpContext().Request;
        request.ContentType = "multipart/form-data; boundary=example";
        var attachments = new FormFileCollection();
        attachments.AddRange(files);
        request.Form = new FormCollection(null, attachments);
        return request;
    }

    private readonly IUploadReader _reader = new MultipartUploadReader();
}
