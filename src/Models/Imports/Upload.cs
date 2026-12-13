namespace AIShiftImporter.Models;

/// <summary>Original upload retained for processing and manual review.</summary>
public sealed class Upload
{
    /// <summary>Captures a private copy of the supplied file.</summary>
    /// <param name="name">Base file name.</param>
    /// <param name="content">Unmodified attachment.</param>
    public Upload(string name, ReadOnlySpan<byte> content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (content.IsEmpty)
        {
            throw new ArgumentException("A schedule cannot be empty.", nameof(content));
        }

        Name = name;
        _content = content.ToArray();
    }

    /// <summary>Opens an independent read-only stream positioned at the start of the upload.</summary>
    public Stream OpenRead() => new MemoryStream(_content, writable: false);

    /// <summary>Gets the original file name.</summary>
    public string Name { get; }

    /// <summary>Gets a read-only view of the captured bytes.</summary>
    public ReadOnlySpan<byte> Content => _content;

    private readonly byte[] _content;
}
