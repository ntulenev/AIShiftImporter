using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Hosting;

/// <summary>Keeps unrecognized files available for review when AI is disabled.</summary>
internal sealed class ManualFallback : IRosterAgent
{
    /// <inheritdoc />
    public Task<Proposal> ExtractAsync(Upload file, List<Evidence> trace, CancellationToken ct) =>
        Task.FromResult(new Proposal("manual", [], "AI is disabled. Enter the shifts manually."));
}
