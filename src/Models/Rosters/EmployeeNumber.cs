using System.Diagnostics.CodeAnalysis;

namespace AIShiftImporter.Models;

/// <summary>An exact, case-sensitive personnel number, independent of directory membership.</summary>
public sealed record EmployeeNumber
{
    /// <summary>Reads a personnel number from a trusted directory entry.</summary>
    /// <param name="value">Nonblank identifier without control characters.</param>
    public EmployeeNumber(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException("Invalid employee number.", nameof(value));
        }

        Value = value;
    }

    /// <summary>Checks an external value without guessing or normalizing the employee's identity.</summary>
    /// <param name="value">Untrusted personnel number.</param>
    public static bool IsValid([NotNullWhen(true)] string? value) =>
        !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl);

    /// <inheritdoc />
    public override string ToString() => Value;

    /// <summary>Gets the exact directory key.</summary>
    public string Value { get; }
}
