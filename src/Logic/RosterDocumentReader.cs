using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Logic;

/// <summary>Selects the first document handler that recognizes the supplied file.</summary>
public sealed class RosterDocumentReader : IRosterDocumentReader
{
    /// <summary>Uses the document handlers in registration order.</summary>
    /// <param name="formats">Supported readers for nonstandard schedules.</param>
    public RosterDocumentReader(IEnumerable<IDocumentFormat> formats)
    {
        ArgumentNullException.ThrowIfNull(formats);
        _formats = [.. formats];
    }

    /// <inheritdoc />
    public RosterDocument Open(Upload file, ProcessingTrace trace, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(trace);
        ct.ThrowIfCancellationRequested();
        foreach (var format in _formats)
        {
            if (format.TryOpen(file, trace, ct) is { } document)
            {
                return document;
            }
        }

        throw new InvalidDataException("Unsupported schedule format.");
    }

    private readonly IDocumentFormat[] _formats;
}
