namespace AIShiftImporter.Models;

/// <summary>Closed set of processing methods with stable storage and API codes.</summary>
public sealed record ImportMethod
{
    private ImportMethod(string code)
    {
        Code = code;
    }

    /// <summary>Gets the wire value stored with the import.</summary>
    public string Code { get; }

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
