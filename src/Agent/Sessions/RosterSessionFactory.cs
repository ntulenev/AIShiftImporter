using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Starts a model session with the input appropriate to the document.</summary>
public sealed class RosterSessionFactory : IRosterSessionFactory
{
    /// <summary>Creates the session factory.</summary>
    /// <param name="model">Model adapter for a single conversation.</param>
    public RosterSessionFactory(IRosterModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
    }

    /// <inheritdoc />
    public IRosterSession Start(RosterDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Image is { } image)
        {
            return _model.FromImage(image, document.MediaType!);
        }

        return document.IsWorkbook ? _model.FromWorkbook(document.SheetNames) : _model.FromText(document.Text!);
    }

    private readonly IRosterModel _model;
}
