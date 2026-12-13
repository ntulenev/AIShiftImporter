namespace AIShiftImporter.Abstractions;

/// <summary>Identifies the failed operation without exposing provider diagnostics.</summary>
public enum ProcessingFault
{
    /// <summary>The employee directory could not answer a lookup.</summary>
    Directory,

    /// <summary>A completed call could not be recorded.</summary>
    Accounting,

    /// <summary>The provider returned an unreadable response.</summary>
    ModelResponse,

    /// <summary>The provider rejected the configured credentials.</summary>
    Configuration,

    /// <summary>The model request failed.</summary>
    ModelRequest,

    /// <summary>The model request exceeded its own timeout.</summary>
    ModelTimeout,

    /// <summary>The processing deadline expired.</summary>
    Deadline,

    /// <summary>An unexpected application error interrupted the import.</summary>
    Internal
}
