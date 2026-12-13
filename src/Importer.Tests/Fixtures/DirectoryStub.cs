using System.Collections.Immutable;
using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace Importer.Tests;

internal sealed class DirectoryStub : IEmployeeDirectory
{
    public Task<ImmutableArray<Employee>> LookupAsync(IReadOnlyCollection<EmployeeNumber> ids, CancellationToken ct) =>
        Task.FromResult(ids.Where(id => id.Value != "E999")
            .Select(id => new Employee(id, "Name", "Team")).ToImmutableArray());
}
