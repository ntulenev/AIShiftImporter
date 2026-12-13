using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>A read-only, scoped staff lookup available to the agent.</summary>
public interface IEmployeeDirectory
{
    /// <summary>Looks up matching staff by exact personnel numbers.</summary>
    /// <param name="ids">Numbers found in this report.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task<Employee[]> LookupAsync(EmployeeNumber[] ids, CancellationToken ct);
}

/// <summary>Resolves unfamiliar partner documents into candidate rows.</summary>
public interface IRosterAgent
{
    /// <summary>Reads evidence without modifying the schedule.</summary>
    /// <param name="job">Claimed partner report and attempt number.</param>
    /// <param name="trace">Observable steps to append.</param>
    /// <param name="ct">Cancellation signal.</param>
    Task<Proposal> ExtractAsync(Job job, List<Evidence> trace, CancellationToken ct);
}
