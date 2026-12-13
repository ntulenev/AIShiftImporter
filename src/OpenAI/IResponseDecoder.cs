namespace AIShiftImporter.OpenAI;

/// <summary>Translates a Responses API message into an action and private conversation state.</summary>
public interface IResponseDecoder
{
    /// <summary>Decodes the response body and validates the tool arguments.</summary>
    /// <param name="body">UTF-8 response stream owned by the caller.</param>
    /// <param name="ct">Response read cancellation.</param>
    Task<DecodedResponse> DecodeAsync(Stream body, CancellationToken ct);
}
