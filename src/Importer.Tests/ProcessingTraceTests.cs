using AIShiftImporter.Models;
using Xunit;

namespace Importer.Tests;

public sealed class ProcessingTraceTests
{
    [Fact]
    public void SnapshotsRetainTheirOrderAndNeverMixAttempts()
    {
        var first = new Job(Guid.NewGuid(), 1, new("note.txt", [1]));
        var retry = new Job(first.Id, 2, first.File);
        var original = first.Trace.Snapshot();

        first.Trace.Append(new("Read", "File opened"));
        var beforeLookup = first.Trace.Snapshot();
        first.Trace.Append(new("Lookup", "E104 found"));

        Assert.Equal("Upload received", Assert.Single(original).Action);
        Assert.Equal(["Upload received", "Read"], beforeLookup.Select(e => e.Action));
        Assert.Equal(["Upload received", "Read", "Lookup"], first.Trace.Snapshot().Select(e => e.Action));
        Assert.Contains("attempt 2", Assert.Single(retry.Trace.Snapshot()).Detail);
        Assert.Throws<ArgumentException>(() => first.Trace.Append(new(" ", "Invalid step")));
        Assert.Equal(3, first.Trace.Snapshot().Length);
    }

    [Fact]
    public void FileContentsCannotChangeBetweenAttempts()
    {
        byte[] source = [1, 2];
        var upload = new Upload("note.txt", source);
        source[0] = 9;
        using var original = upload.OpenRead();
        Assert.False(original.CanWrite);
        Assert.Equal(1, original.ReadByte());
        using var retry = upload.OpenRead();
        Assert.Equal(1, retry.ReadByte());
        Assert.Equal(2, upload.Content[1]);
    }

    [Fact]
    public void MissingEmployeeCannotBeHiddenByALaterLookup()
    {
        var checks = new RosterEvidence();
        var unknown = checks.RecordLookup([_employee.Id], []);
        Assert.Equal(_employee.Id, Assert.Single(unknown));
        Assert.Empty(checks.RecordLookup([_employee.Id], [_employee]));
        var result = checks.Submit([_row], null, true, "Source", null);
        Assert.Contains("E104", result.Issue);
        Assert.Equal(_row, Assert.Single(result.Rows));
    }

    [Fact]
    public void OnlyRequestedNumbersAndCompleteEvidenceCanSupportAProposal()
    {
        var checks = new RosterEvidence();
        checks.RecordLookup([], [_employee]);
        Assert.NotNull(checks.Submit([_row], null, true, "Source", null).Issue);
        checks.RecordLookup([_employee.Id], [_employee]);
        Assert.NotNull(checks.Submit([_row], null, true, " ", null).Issue);
        Assert.NotNull(checks.Submit([_row], null, false, "Source", null).Issue);
        Assert.NotNull(checks.Submit([_row], new HashSet<EmployeeNumber>(), true, "Source", null).Issue);
        Assert.Null(checks.Submit([_row], null, true, "Source", null).Issue);
    }

    private static readonly Employee _employee = new(new("E104"), "Jane", "Team");
    private static readonly Draft _row = new("E104", "2026-12-16", "20:00", "08:00");
}
