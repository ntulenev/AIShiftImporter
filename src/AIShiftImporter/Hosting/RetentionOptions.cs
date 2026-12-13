namespace AIShiftImporter.Hosting;

/// <summary>Optional lifetime for original documents after a final decision.</summary>
internal sealed class RetentionOptions
{
    /// <summary>Gets the number of full days to keep an attachment. Zero disables cleanup.</summary>
    public int Days { get; init; }
}
