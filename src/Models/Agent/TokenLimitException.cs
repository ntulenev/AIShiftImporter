namespace AIShiftImporter.Models;

/// <summary>Stops a session before a request would exceed its remaining allowance.</summary>
/// <param name="message">Reason visible to the reviewer.</param>
public sealed class TokenLimitException(string message) : Exception(message);
