using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Hosting;

/// <summary>Keeps unrecognized files available for review when AI is disabled.</summary>
internal sealed class ManualFallback : IRosterAgent
{
    /// <inheritdoc />
    public Task<Proposal> ExtractAsync(IProcessingAttempt job, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(Proposal.Review(ImportMethod.Manual, "AI is disabled. Enter the shifts manually."));
    }
}
