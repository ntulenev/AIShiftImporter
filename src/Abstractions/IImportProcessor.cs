using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>Handles a single leased job independently of queue polling.</summary>
public interface IImportProcessor
{
    /// <summary>Processes an upload and commits the decision if the lease is current.</summary>
    /// <param name="job">Claimed import attempt.</param>
    /// <param name="ct">Host shutdown signal.</param>
    Task ProcessAsync(Job job, CancellationToken ct);
}
