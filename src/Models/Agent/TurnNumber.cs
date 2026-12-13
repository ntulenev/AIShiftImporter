namespace AIShiftImporter.Models;

/// <summary>One-based model step number.</summary>
public sealed record TurnNumber
{
    /// <summary>Validates a model step number at its point of origin.</summary>
    /// <param name="value">Positive sequence number.</param>
    public TurnNumber(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        Value = value;
    }

    /// <summary>Gets the positive model step number.</summary>
    public int Value { get; }
}
