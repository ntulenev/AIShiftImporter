namespace AIShiftImporter.Models;

/// <summary>One-based worker lease number.</summary>
public sealed record AttemptNumber
{
    /// <summary>Validates a worker lease number at its point of origin.</summary>
    /// <param name="value">Positive sequence number.</param>
    public AttemptNumber(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        Value = value;
    }

    /// <summary>Gets the positive worker lease number.</summary>
    public int Value { get; }
}
