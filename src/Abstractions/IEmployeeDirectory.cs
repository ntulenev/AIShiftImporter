using System.Collections.Immutable;
using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>A read-only, scoped staff lookup available to the agent.</summary>
public interface IEmployeeDirectory
{
    /// <summary>Looks up matching staff by exact personnel numbers.</summary>
    /// <param name="ids">Numbers found in this report.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task<ImmutableArray<Employee>> LookupAsync(IReadOnlyCollection<EmployeeNumber> ids, CancellationToken ct);
}
