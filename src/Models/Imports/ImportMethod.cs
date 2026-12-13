namespace AIShiftImporter.Models;

/// <summary>Processing methods with stable codes, including values from historical imports.</summary>
public sealed record ImportMethod
{
    private ImportMethod(string code)
    {
        Code = code;
    }

    /// <summary>Restores an existing method code, including historical values.</summary>
    /// <param name="code">Stored processing method or the initial empty code.</param>
    public static ImportMethod FromStorage(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (code.Any(char.IsControl) || code.Length != code.Trim().Length)
        {
            throw new ArgumentException("Invalid stored method code.", nameof(code));
        }

        return code switch
        {
            "" => Queued,
            "csv" => Csv,
            "agent" => Agent,
            "file" => File,
            "worker" => Worker,
            "manual" => Manual,
            _ => new(code)
        };
    }

    /// <summary>Gets the wire value stored with the import.</summary>
    public string Code { get; }

    /// <summary>Gets the initial method before a reader is chosen.</summary>
    public static ImportMethod Queued { get; } = new(string.Empty);

    /// <summary>Gets the standard partner CSV reader.</summary>
    public static ImportMethod Csv { get; } = new("csv");

    /// <summary>Gets the roster agent.</summary>
    public static ImportMethod Agent { get; } = new("agent");

    /// <summary>Gets manual review or offline fallback.</summary>
    public static ImportMethod Manual { get; } = new("manual");

    /// <summary>Gets the file decoder.</summary>
    public static ImportMethod File { get; } = new("file");

    /// <summary>Gets worker recovery after interrupted attempts.</summary>
    public static ImportMethod Worker { get; } = new("worker");
}
