namespace AIShiftImporter.OpenAI;

/// <summary>Limits the Responses API workload for one uploaded file.</summary>
public sealed class AgentOptions
{
    /// <summary>Gets whether unknown files may be sent to OpenAI.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Gets the model identifier used by SimpleAgent.</summary>
    public string Model { get; init; } = "gpt-5.4-mini";

    /// <summary>Gets or sets the bearer credential supplied by the host environment.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Gets the maximum number of model requests per attempt.</summary>
    public int MaxTurns { get; init; } = 5;

    /// <summary>Gets whether document processing can use the configured model.</summary>
    public bool IsAvailable => Enabled && !string.IsNullOrWhiteSpace(ApiKey);
}
