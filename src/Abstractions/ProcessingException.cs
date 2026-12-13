namespace AIShiftImporter.Abstractions;

/// <summary>Preserves the origin of a failed operation across adapter boundaries.</summary>
public sealed class ProcessingException : Exception
{
    /// <summary>Wraps the original technical failure for diagnostics.</summary>
    /// <param name="fault">Operation that failed.</param>
    /// <param name="cause">Original failure.</param>
    public ProcessingException(ProcessingFault fault, Exception cause) : base(fault.ToString(), cause)
    {
        Fault = fault;
    }

    /// <summary>Gets the failed operation.</summary>
    public ProcessingFault Fault { get; }
}
