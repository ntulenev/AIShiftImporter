namespace AIShiftImporter.Models;

/// <summary>One billable model step within a specific worker attempt.</summary>
public sealed record TokenUsage
{
    /// <summary>Identifies one step for idempotent usage recording.</summary>
    /// <param name="importId">Job charged for the call.</param>
    /// <param name="attempt">Positive worker lease number.</param>
    /// <param name="turn">One-based step in this attempt.</param>
    /// <param name="model">Requested model.</param>
    /// <param name="tokens">Reported or incomplete counts.</param>
    public TokenUsage(Guid importId, AttemptNumber attempt, TurnNumber turn, string model, TokenCounts tokens)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(turn);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentNullException.ThrowIfNull(tokens);
        ImportId = importId;
        Attempt = attempt;
        Turn = turn;
        Model = model;
        Tokens = tokens;
    }

    /// <summary>Gets the job charged for the call.</summary>
    public Guid ImportId { get; }

    /// <summary>Gets the worker lease number.</summary>
    public AttemptNumber Attempt { get; }

    /// <summary>Gets the step number in the current attempt.</summary>
    public TurnNumber Turn { get; }

    /// <summary>Gets the requested model.</summary>
    public string Model { get; }

    /// <summary>Gets the provider usage breakdown.</summary>
    public TokenCounts Tokens { get; }
}
