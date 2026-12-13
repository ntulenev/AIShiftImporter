namespace AIShiftImporter.Agent;

/// <summary>Model identification and processing limits available to the agent.</summary>
/// <param name="Model">Model label used for history and billing.</param>
/// <param name="MaxTurns">Maximum responses per attempt.</param>
/// <param name="RunDescription">Provider instructions, schema version and limits for history.</param>
public sealed record AgentLoopOptions(string Model, int MaxTurns, string? RunDescription = null);
