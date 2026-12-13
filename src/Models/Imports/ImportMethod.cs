namespace AIShiftImporter.Models;

/// <summary>Stable processing method codes shared by the audit log and the HTTP API.</summary>
public static class ImportMethod
{
    /// <summary>Standard partner CSV reader.</summary>
    public const string CSV = "csv";

    /// <summary>Extraction through the roster agent.</summary>
    public const string AGENT = "agent";

    /// <summary>Operator intervention or offline fallback.</summary>
    public const string MANUAL = "manual";

    /// <summary>File decoding or format checks.</summary>
    public const string FILE = "file";

    /// <summary>Worker recovery after interrupted attempts.</summary>
    public const string WORKER = "worker";
}
