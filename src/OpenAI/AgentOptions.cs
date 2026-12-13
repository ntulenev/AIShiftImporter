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

    /// <summary>Gets the cumulative input allowance per attempt.</summary>
    public int MaxInputTokens { get; init; } = 30000;

    /// <summary>Gets the cumulative generated token allowance per attempt.</summary>
    public int MaxOutputTokens { get; init; } = 5000;

    /// <summary>Gets the combined token allowance per attempt.</summary>
    public int MaxTotalTokens { get; init; } = 35000;

    /// <summary>Gets the reproducible parameters recorded for each extraction.</summary>
    public string RunDescription => $"{Model} · {PROMPT_VERSION} · {TOOL_VERSION} · {MaxTurns} turns · "
        + $"input {MaxInputTokens}, output {MaxOutputTokens}, total {MaxTotalTokens} · effort none";

    internal const string PROMPT_VERSION = "roster-v1";
    private const string TOOL_VERSION = "tools-v1";
}
