using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Ordered observations from one attempt. Completion seals the history for publication.</summary>
public sealed class ProcessingTrace
{
    internal ProcessingTrace() { }

    /// <summary>Appends an observation without granting access to earlier entries.</summary>
    /// <param name="entry">The next reader or agent observation.</param>
    public void Append(Evidence entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Action);
        lock (_gate)
        {
            EnsureOpen();
            _steps = _steps.Add(entry);
        }
    }

    /// <summary>Returns the history as it stands at the time of the call.</summary>
    public ImmutableArray<Evidence> Snapshot()
    {
        lock (_gate)
        {
            return _steps;
        }
    }

    internal ImmutableArray<Evidence> Seal()
    {
        lock (_gate)
        {
            EnsureOpen();
            _sealed = true;
            return _steps;
        }
    }

    private void EnsureOpen()
    {
        if (_sealed)
        {
            throw new InvalidOperationException("The attempt is complete.");
        }
    }

    private readonly Lock _gate = new();
    private ImmutableArray<Evidence> _steps = [];
    private bool _sealed;
}
