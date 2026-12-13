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
        var expected = Example("details");
        expected["stage"] = stage.ToString();
        expected["pending"] = pending;
        expected["status"] = status;
        AssertJson(new ImportDetailsResponse(import), expected.ToJsonString());
        expected["rows"] = new JsonArray();
        expected["trace"] = new JsonArray();
        AssertJson(ImportResponse.From(import), expected.ToJsonString());
    }

    [Fact]
    public void SubmissionSettingsAndReviewKeepTheirPublicNames()
    {
        AssertJson(new ImportAcceptedResponse(Guid.Empty), Example("receipt").ToJsonString());
        AssertJson(new SettingsResponse(true), Example("settings").ToJsonString());
        var body = Example("review").ToJsonString();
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
        AssertJson(ScheduleResponse.From([employee], [shift], 1), Example("schedule").ToJsonString());
        AssertJson(DailyUsageResponse.From(new(new(2026, 12, 19), 1, 2, 30, 5, 35, 1)),
            Example("usage").ToJsonString());
    }

    private static JsonNode Example(string name) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "portal.json")))![name]!;

    private static void AssertJson<T>(T value, string expected)
    {
        var actual = JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web);
        JsonNode.DeepEquals(actual, JsonNode.Parse(expected)).Should().BeTrue($"the response was {actual}");
    }
}
