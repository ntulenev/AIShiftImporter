using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Starts a model session with the input appropriate to the document.</summary>
public interface IRosterSessionFactory
{
    /// <summary>Selects the input representation.</summary>
    /// <param name="document">Opened partner document.</param>
    IRosterSession Start(RosterDocument document);
}
