namespace AIShiftImporter.Models;

/// <summary>Observable evidence produced by the pipeline.</summary>
/// <param name="Action">Reader, tool or decision.</param>
/// <param name="Detail">Operator-facing result.</param>
public sealed record Evidence(string Action, string Detail);
