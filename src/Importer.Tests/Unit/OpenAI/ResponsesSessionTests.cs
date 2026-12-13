using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AIShiftImporter.Models;
using AIShiftImporter.OpenAI;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ResponsesSessionTests
{
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, 2)]
    [InlineData(HttpStatusCode.BadGateway, 1)]
    public async Task OnlyAnExplicitRefusalCanRepeatTheRequestAsync(HttpStatusCode status, int calls)
    {
        var handler = new Mock<HttpMessageHandler>(MockBehavior.Strict);
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync",
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(status) { Headers = { RetryAfter = new(TimeSpan.Zero) } });
        factory.Setup(f => f.CreateClient(string.Empty)).Returns(() => new HttpClient(handler.Object, false));
        var options = Options.Create(new AgentOptions { ApiKey = "offline" });
        var session = new ResponsesModel(factory.Object, options, new ResponseDecoder()).FromText("test");
        await FluentActions.Awaiting(() => session.NextAsync(CancellationToken.None))
            .Should().ThrowAsync<HttpRequestException>();
        handler.Protected().Verify("SendAsync", Times.Exactly(calls),
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task ImageSendsOnlyImageContentAndRequiresOneReplyForEachToolCallAsync()
    {
        var file = new Upload("photo.png", [1, 2, 3]);
        var handler = new Mock<HttpMessageHandler>(MockBehavior.Strict);
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var decoder = new Mock<IResponseDecoder>(MockBehavior.Strict);
        var step = new ModelStep(new LookupEmployees([new("E104")]), "lookup", new(4, 2, 6));
        decoder.Setup(d => d.DecodeAsync(It.IsAny<Stream>(), CancellationToken.None))
            .ReturnsAsync(new DecodedResponse(step, "call-1", []));
        handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync",
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns(async (HttpRequestMessage request, CancellationToken ct) =>
            {
                request.Method.Should().Be(HttpMethod.Post);
                request.Headers.Authorization!.Parameter.Should().Be("offline-key");
                var body = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
                body.GetProperty("instructions").GetString().Should().Contain("lookup_employees")
                    .And.Contain("sourceText").And.Contain("submit_roster");
                var part = body.GetProperty("input")[0].GetProperty("content")[0];
                part.GetProperty("type").GetString().Should().Be("input_image");
                part.GetProperty("image_url").GetString().Should().Be("data:image/png;base64,AQID");
                body.GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("name").GetString())
                    .Should().NotContain("table_read");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
            });
        factory.Setup(f => f.CreateClient(string.Empty)).Returns(() => new HttpClient(handler.Object, false));
        var options = Options.Create(new AgentOptions { ApiKey = "offline-key" });
        var session = new ResponsesModel(factory.Object, options, decoder.Object).FromImage(file, "image/png");

        var first = await session.NextAsync(CancellationToken.None);

        first.Should().BeSameAs(step);
        var advance = () => session.NextAsync(CancellationToken.None);
        await advance.Should().ThrowExactlyAsync<InvalidOperationException>();
        session.ReportEmployees([new("E104")], []);
        FluentActions.Invoking(() => session.ReportEmployees([], []))
            .Should().ThrowExactly<InvalidOperationException>();
        factory.Verify(f => f.CreateClient(string.Empty), Times.Once);
        decoder.Verify(d => d.DecodeAsync(It.IsAny<Stream>(), CancellationToken.None), Times.Once);
        handler.VerifyAll();
    }
}
