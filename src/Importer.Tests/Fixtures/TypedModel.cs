using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace Importer.Tests;

internal sealed class TypedModel : IRosterModel, IRosterSession
{
    public IRosterSession FromText(string text)
    {
        Source = text;
        return this;
    }

    public IRosterSession FromWorkbook(IEnumerable<string> names) => throw new NotSupportedException();

    public IRosterSession FromImage(Upload file, string mediaType) => throw new NotSupportedException();

    public Task<ModelStep> NextAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_steps.Dequeue());
    }

    public void ReportSheet(Worksheet? sheet) => throw new NotSupportedException();

    public void ReportEmployees(IEnumerable<EmployeeNumber> found, IEnumerable<EmployeeNumber> missing)
    {
        Confirmed = found.Single();
        AssertNoMissing(missing);
    }

    private static void AssertNoMissing(IEnumerable<EmployeeNumber> missing)
    {
        if (missing.Any())
        {
            throw new InvalidOperationException("The scripted employee must exist.");
        }
    }

    internal string? Source { get; private set; }
    internal EmployeeNumber? Confirmed { get; private set; }

    private readonly Queue<ModelStep> _steps = new([
        new(new LookupEmployees([new("E104")]), "Check employee", new(4, 2, null)),
        new(new SubmitRoster([new("E104", "2026-12-19", "20:00", "08:00")], "Original note", "",
            [new("", [], 1, "E104 2026-12-19 20:00 to 08:00")]),
            "Propose shift", new(null, null, 8))
    ]);
}
