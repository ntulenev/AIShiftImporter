using System.Text;
using AIShiftImporter.Models;
using AIShiftImporter.OpenAI;
using Xunit;

namespace Importer.Tests;

public sealed class ResponseDecoderTests
{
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

        var lookup = Assert.IsType<LookupEmployees>(response.Step.Action);
        Assert.Equal(new EmployeeNumber("E104"), Assert.Single(lookup.Numbers));
        Assert.Equal("c1", response.CallId);
        Assert.Equal(2, response.Output.Length);
        Assert.Equal(13, response.Step.Tokens.Total);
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
        Assert.IsType<RequestReview>(response.Step.Action);
        Assert.Equal(19, response.Step.Tokens.Total);
    }

    [Fact]
    public void PartialUsageStaysUnknownAndInvalidValuesCannotBeBilled()
    {
        Assert.Null(new TokenCounts(10, null, null).Total);
        Assert.Equal(0, new TokenCounts(0, 0, null).Total);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TokenCounts(0, -1, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TokenUsage(Guid.NewGuid(), 1, 0, "test", new(1, 1, 2)));
    }

    private static async Task<DecodedResponse> DecodeAsync(string response)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(response));
        return await new ResponseDecoder().DecodeAsync(stream, CancellationToken.None);
    }
}
