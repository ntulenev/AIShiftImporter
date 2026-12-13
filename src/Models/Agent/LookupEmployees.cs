using System.Collections.Immutable;

namespace AIShiftImporter.Models;

/// <summary>Requests an exact personnel number lookup.</summary>
/// <param name="Numbers">Distinct personnel numbers supplied by the model.</param>
public sealed record LookupEmployees(ImmutableArray<EmployeeNumber> Numbers) : RosterAction;
