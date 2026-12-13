using AIShiftImporter.Models;

namespace AIShiftImporter.Abstractions;

/// <summary>A durable job and its delivery metadata.</summary>
/// <param name="Job">Leased processing attempt.</param>
/// <param name="Parent">W3C trace context saved by the producer.</param>
/// <param name="Age">Time since the upload was accepted.</param>
public sealed record ClaimedJob(Job Job, string? Parent, TimeSpan Age);
