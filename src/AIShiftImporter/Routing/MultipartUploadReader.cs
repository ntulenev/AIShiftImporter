using AIShiftImporter.Models;

namespace AIShiftImporter.Routing;

/// <summary>Applies the upload limits and reads the single supported multipart attachment.</summary>
internal sealed class MultipartUploadReader : IUploadReader
{
    /// <inheritdoc />
    public async Task<UploadReadResult> ReadAsync(HttpRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.HasFormContentType || request.Headers["Sec-Fetch-Site"] == "cross-site")
        {
            return new("Send multipart/form-data with a file field.");
        }

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(ct);
        }
        catch (InvalidDataException)
        {
            return new("Invalid multipart form.");
        }

        var file = form.Files.GetFile("file");
        if (file is null || form.Files.Count != 1 || file.Length is 0 or > MAX_BYTES)
        {
            return new("Select one nonempty file up to 4 MiB.");
        }

        string name = Path.GetFileName(file.FileName);
        if (name.Length > MAX_NAME || name.Any(char.IsControl) || !_extensions.Contains(Path.GetExtension(name)))
        {
            return new("Supported formats include CSV, TXT, XLSX, JPEG and PNG.");
        }

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return new(new Upload(name, stream.GetBuffer().AsSpan(0, (int)stream.Length)));
    }

    private const int MAX_BYTES = 4 * 1024 * 1024;
    private const int MAX_NAME = 200;
    private static readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".csv", ".txt", ".xlsx", ".png", ".jpg", ".jpeg"
    };
}
