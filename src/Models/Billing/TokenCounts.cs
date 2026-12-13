namespace AIShiftImporter.Models;

/// <summary>Nonnegative provider counts with an optional breakdown.</summary>
public sealed record TokenCounts
{
    /// <summary>Uses the reported total or computes it when both components are available.</summary>
    /// <param name="input">Input tokens including cached input.</param>
    /// <param name="output">Output tokens including reasoning.</param>
    /// <param name="total">Reported total, if available.</param>
    public TokenCounts(int? input, int? output, int? total)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(input.GetValueOrDefault(), nameof(input));
        ArgumentOutOfRangeException.ThrowIfNegative(output.GetValueOrDefault(), nameof(output));
        ArgumentOutOfRangeException.ThrowIfNegative(total.GetValueOrDefault(), nameof(total));
        Input = input;
        Output = output;
        Total = total ?? checked(input + output);
    }

    /// <summary>Gets the input count when reported.</summary>
    public int? Input { get; }

    /// <summary>Gets the output count when reported.</summary>
    public int? Output { get; }

    /// <summary>Gets the known total, or null for incomplete usage data.</summary>
    public int? Total { get; }
}
