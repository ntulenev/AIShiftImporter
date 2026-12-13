using AIShiftImporter.Models;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Unit")]
public sealed class ProcessingTraceTests
{
    [Fact]
    public void IncompleteEmployeeNumberKeepsTheOriginalDraftForReview()
    {
        var incomplete = _row with { EmployeeId = "" };
        var evidence = new RosterEvidence();
        evidence.RecordLookup([_employee.Id], [_employee]);

        var result = evidence.Submit([incomplete], null, true, "No number", null);

        result.Rows.Should().Equal(incomplete);
        result.Issue.Should().Contain("employee number");
    }

    [Fact]
    public void SnapshotsRetainTheirOrderAndNeverMixAttempts()
    {
        var first = new Job(Guid.NewGuid(), new(1), new("note.txt", [1]));
        var retry = new Job(first.Id, new(2), first.File);
        var original = first.Trace.Snapshot();

        first.Trace.Append(new("Read", "File opened"));
        var beforeLookup = first.Trace.Snapshot();
        first.Trace.Append(new("Lookup", "E104 found"));

        original.Should().ContainSingle().Which.Action.Should().Be("Upload received");
        beforeLookup.Select(e => e.Action).Should().Equal("Upload received", "Read");
        first.Trace.Snapshot().Select(e => e.Action).Should().Equal("Upload received", "Read", "Lookup");
        retry.Trace.Snapshot().Should().ContainSingle().Which.Detail.Should().Contain("attempt 2");
        FluentActions.Invoking(() => first.Trace.Append(new(" ", "Invalid step")))
            .Should().ThrowExactly<ArgumentException>();
        first.Trace.Snapshot().Length.Should().Be(3);
    }

    [Fact]
    public void FileContentsCannotChangeBetweenAttempts()
    {
        byte[] source = [1, 2];
        var upload = new Upload("note.txt", source);
        source[0] = 9;
        using var original = upload.OpenRead();
        original.CanWrite.Should().BeFalse();
        original.ReadByte().Should().Be(1);
        using var retry = upload.OpenRead();
        retry.ReadByte().Should().Be(1);
        upload.Content[1].Should().Be(2);
    }

    [Fact]
    public void MissingEmployeeCannotBeHiddenByALaterLookup()
    {
        var checks = new RosterEvidence();
        var unknown = checks.RecordLookup([_employee.Id], []);
        unknown.Should().ContainSingle().Which.Should().Be(_employee.Id);
        checks.RecordLookup([_employee.Id], [_employee]).Should().BeEmpty();
        var result = checks.Submit([_row], null, true, "Source", null);
        result.Issue.Should().Contain("E104");
        result.Rows.Should().ContainSingle().Which.Should().Be(_row);
    }

    [Fact]
    public void OnlyRequestedNumbersAndCompleteEvidenceCanSupportAProposal()
    {
        var checks = new RosterEvidence();
        checks.RecordLookup([], [_employee]);
        checks.Submit([_row], null, true, "Source", null).Issue.Should().NotBeNull();
        checks.RecordLookup([_employee.Id], [_employee]);
        checks.Submit([_row], null, true, " ", null).Issue.Should().NotBeNull();
        checks.Submit([_row], null, false, "Source", null).Issue.Should().NotBeNull();
        checks.Submit([_row], new HashSet<EmployeeNumber>(), true, "Source", null).Issue.Should().NotBeNull();
        checks.Submit([_row], null, true, "Source", null).Issue.Should().BeNull();
    }

    private static readonly Employee _employee = new(new("E104"), "Jane", "Team");
    private static readonly Draft _row = new("E104", "2026-12-16", "20:00", "08:00");
}
