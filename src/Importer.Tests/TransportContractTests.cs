using System.Text.Json;
using System.Text.Json.Nodes;
using AIShiftImporter.Models;
using AIShiftImporter.Transport;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class TransportContractTests
{
    [Theory]
    [InlineData(Stage.Processing, "in_progress", false)]
    [InlineData(Stage.Pending, "failed", true)]
    [InlineData(Stage.Rejected, "failed", false)]
    [InlineData(Stage.Failed, "failed", false)]
    [InlineData(Stage.Imported, "ok", false)]
    public void HistoryAndDetailsHaveTheSameEnvelope(Stage stage, string status, bool pending)
    {
        var import = new Import(Guid.Empty, "file.csv", DateTime.UnixEpoch, DateTime.UnixEpoch,
            stage, ImportMethod.Csv, 0, null, [new("E104", "2026-12-19", "08:00", "16:00")], [new("CSV", "Read")]);
        var expected = JsonNode.Parse("""
            {
              "id":"00000000-0000-0000-0000-000000000000","name":"file.csv",
              "createdAt":"1970-01-01T00:00:00Z","updatedAt":"1970-01-01T00:00:00Z",
              "method":"csv","count":0,"issue":null,"rows":[],"trace":[]
            }
            """)!;
        expected["stage"] = stage.ToString();
        expected["pending"] = pending;
        expected["status"] = status;
        AssertJson(ImportResponse.From(import), expected.ToJsonString());

        expected["rows"] = JsonNode.Parse("""
            [{"employeeId":"E104","date":"2026-12-19","start":"08:00","end":"16:00"}]
            """);
        expected["trace"] = JsonNode.Parse("""[{"action":"CSV","detail":"Read"}]""");
        AssertJson(new ImportDetailsResponse(import), expected.ToJsonString());
    }

    [Fact]
    public void SubmissionSettingsAndReviewKeepTheirPublicNames()
    {
        AssertJson(new ImportAcceptedResponse(Guid.Empty),
            """{"id":"00000000-0000-0000-0000-000000000000","status":"in_progress"}""");
        AssertJson(new SettingsResponse(true), """{"aiEnabled":true}""");
        const string body = """
            {"reject":false,"rows":[{"employeeId":"E104","date":"2026-12-19","start":"20:00","end":"08:00"}]}
            """;
        var request = JsonSerializer.Deserialize<ReviewRequest>(body, JsonSerializerOptions.Web)!;
        request.ToDrafts().Should().ContainSingle().Which.Should().Be(new Draft("E104",
            "2026-12-19", "20:00", "08:00"));
        AssertJson(request, body);
    }

    [Fact]
    public void SchedulePreservesLocalTimeAndBillingUsesUtcDays()
    {
        var employee = new Employee(new("E104"), "Anna", "Support");
        var start = new DateTime(2026, 12, 19, 20, 0, 0);
        var shift = new Shift(employee.Id, start, start.AddHours(12), Guid.Empty);
        AssertJson(ScheduleResponse.From([employee], [shift], 1), """
            {"employees":[{"id":"E104","name":"Anna","team":"Support"}],"pending":1,
             "shifts":[{"employeeId":"E104","start":"2026-12-19T20:00:00","end":"2026-12-20T08:00:00",
                        "importId":"00000000-0000-0000-0000-000000000000"}]}
            """);
        AssertJson(DailyUsageResponse.From(new(new(2026, 12, 19), 1, 2, 30, 5, 35, 1)), """
            {"day":"2026-12-19","imports":1,"calls":2,"input":30,"output":5,"total":35,"missing":1}
            """);
    }

    private static void AssertJson<T>(T value, string expected)
    {
        var actual = JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web);
        JsonNode.DeepEquals(actual, JsonNode.Parse(expected)).Should().BeTrue($"the response was {actual}");
    }
}
