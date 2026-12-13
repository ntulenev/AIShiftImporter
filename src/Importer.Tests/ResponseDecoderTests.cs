using System.Text;
using System.Text.Json;
using AIShiftImporter.Models;
using AIShiftImporter.OpenAI;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ResponseDecoderTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"status":"completed"}""")]
    [InlineData("""{"status":"completed","output":{}}""")]
    public async Task MissingResponseEnvelopeRequiresReviewWithUnknownUsageAsync(string body)
    {
        var decoded = await DecodeAsync(body);

        decoded.Step.Action.Should().BeOfType<RequestReview>();
        decoded.Step.Tokens.Total.Should().BeNull();
        decoded.CallId.Should().BeNull();
    }

    [Theory]
    [InlineData("lookup_employees", """{"ids":["E104"," "]}""")]
    [InlineData("lookup_employees", """{"ids":null}""")]
    [InlineData("lookup_employees", "[]")]
    [InlineData("submit_roster", """{"rows":[null],"issue":"","evidence":"note"}""")]
    [InlineData("submit_roster", """{"rows":null,"issue":"","evidence":"note"}""")]
    [InlineData("submit_roster", """{"rows":[],"evidence":"note"}""")]
    [InlineData("table_read", """{"sheet":42}""")]
    [InlineData("", "{}")]
    [InlineData("table_read", null)]
    [InlineData("submit_roster", """{"rows":[],"evidence":"bad\u0000text","issue":""}""")]
    [InlineData("submit_roster", """{"rows":[{"date":"\u0000"}],"issue":"","evidence":"note"}""")]
    [InlineData("table_read", """{"sheet":"A\u0000B"}""")]
    public async Task InvalidToolDataCannotProduceAnExecutableActionAsync(string name, string? arguments)
    {
        var body = JsonSerializer.Serialize(new
        {
            status = "completed",
            output = new[] { new { type = "function_call", call_id = "step1", name, arguments } },
            usage = new { input_tokens = -1, output_tokens = 2, total_tokens = 12 }
        });

        var decoded = await DecodeAsync(body);

        decoded.Step.Action.Should().BeOfType<RequestReview>();
        decoded.Step.Tokens.Should().Be(new TokenCounts(null, 2, 12));
    }

    [Fact]
    public async Task PreservesReasoningAndCallIdForStatelessReplayAsync()
    {
        var response = await DecodeAsync("""
            {
              "status":"completed","usage":{"input_tokens":8,"output_tokens":5},
              "output":[
                {"type":"reasoning","id":"r1"},
                {"type":"function_call","call_id":"c1","name":"lookup_employees",
                 "arguments":"{\"ids\":[\"E104\",\"E104\"]}"}
              ]
            }
            """);

        var lookup = response.Step.Action.Should().BeOfType<LookupEmployees>().Which;
        lookup.Numbers.Should().ContainSingle().Which.Should().Be(new EmployeeNumber("E104"));
        response.CallId.Should().Be("c1");
        response.Output.Length.Should().Be(2);
        response.Step.Tokens.Total.Should().Be(13);
    }

    [Theory]
    [InlineData("incomplete", "[]")]
    [InlineData("completed", "[]")]
    [InlineData("completed", """[{"type":"function_call"},{"type":"function_call"}]""")]
    [InlineData("completed", """[{"type":"function_call","call_id":"1","name":"bad","arguments":"{}"}]""")]
    [InlineData("completed", """[{"type":"function_call","call_id":"1","name":"submit_roster","arguments":"{"}]""")]
    [InlineData("completed", """[{"type":"function_call","call_id":"1","name":"submit_roster","arguments":"{}"}]""")]
    public async Task UnusableCallsPreserveBillingAndRequireReviewAsync(string status, string output)
    {
        var response = await DecodeAsync($$$"""
            {"status":"{{{status}}}","output":{{{output}}},"usage":{"total_tokens":19}}
            """);
        response.Step.Action.Should().BeOfType<RequestReview>();
        response.Step.Tokens.Total.Should().Be(19);
    }

    [Fact]
    public void PartialUsageStaysUnknownAndInvalidValuesCannotBeBilled()
    {
        new TokenCounts(10, null, null).Total.Should().BeNull();
        new TokenCounts(0, 0, null).Total.Should().Be(0);
        FluentActions.Invoking(() => new TokenCounts(0, -1, null))
            .Should().ThrowExactly<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new TokenUsage(Guid.NewGuid(), new(1), new(0), "test", new(1, 1, 2)))
            .Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    private static async Task<DecodedResponse> DecodeAsync(string response)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(response));
        return await new ResponseDecoder().DecodeAsync(stream, CancellationToken.None);
    }
}
