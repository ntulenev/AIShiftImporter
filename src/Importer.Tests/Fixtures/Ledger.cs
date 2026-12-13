using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace Importer.Tests;

internal sealed class Ledger : ITokenLedger
{
    public Task RecordAsync(TokenUsage usage, CancellationToken ct)
    {
        Rows.Add(usage);
        return Task.CompletedTask;
    }

    internal List<TokenUsage> Rows { get; } = [];
}
