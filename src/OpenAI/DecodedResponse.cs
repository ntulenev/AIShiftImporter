using System.Collections.Immutable;
using System.Text.Json;
using AIShiftImporter.Models;

namespace AIShiftImporter.OpenAI;

/// <summary>Adapter-local representation of an OpenAI response.</summary>
/// <param name="Step">Provider-independent decision and usage.</param>
/// <param name="CallId">Identifier for the next tool result.</param>
/// <param name="Output">Original output items needed for stateless replay.</param>
public sealed record DecodedResponse(ModelStep Step, string? CallId, ImmutableArray<JsonElement> Output);
