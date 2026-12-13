using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace Importer.Tests;

internal sealed class ModelGuard : IModelRunGuard
{
    public Task<bool> TryStartAsync(IProcessingAttempt job, CancellationToken ct) => Task.FromResult(true);
}
