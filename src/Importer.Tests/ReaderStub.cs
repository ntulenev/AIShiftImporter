using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace Importer.Tests;

internal sealed class ReaderStub : IStructuredRosterParser, IRosterAgent
{
    public Proposal? TryParse(Upload file, ProcessingTrace trace, CancellationToken ct)
    {
        Calls.Add("Parser");
        return DirectResult;
    }

    public Task<Proposal> ExtractAsync(IProcessingAttempt job, CancellationToken ct)
    {
        Calls.Add("Agent");
        return Task.FromResult(Proposal.Review(ImportMethod.Agent, "Check the note."));
    }

    internal Proposal? DirectResult { get; init; }
    internal List<string> Calls { get; } = [];
}
