namespace AIShiftImporter.Models;

/// <summary>A case-sensitive partner request identifier.</summary>
public sealed record IdempotencyKey
{
    /// <summary>Validates an incoming request key.</summary>
    /// <param name="value">One opaque identifier.</param>
    public IdempotencyKey(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException("Invalid idempotency key.", nameof(value));
        }

        Value = value;
    }

    /// <summary>Checks the allowed length and alphabet for an HTTP key.</summary>
    /// <param name="value">Untrusted header value.</param>
    public static bool IsValid(string? value) => value is { Length: > 0 and <= MAX_LENGTH }
        && value.All(c => char.IsAsciiLetterOrDigit(c) || PUNCTUATION.Contains(c));

    /// <summary>Gets the exact client identifier.</summary>
    public string Value { get; }

    private const int MAX_LENGTH = 128;
    private const string PUNCTUATION = "-_.~";
}
