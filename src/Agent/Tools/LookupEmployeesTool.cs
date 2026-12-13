using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;

namespace AIShiftImporter.Agent;

/// <summary>Checks requested employee numbers against the scoped directory.</summary>
public sealed class LookupEmployeesTool : ILookupEmployeesTool
{
    /// <summary>Creates the employee lookup tool.</summary>
    /// <param name="directory">Read-only exact employee lookup.</param>
    public LookupEmployeesTool(IEmployeeDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        _directory = directory;
    }

    /// <inheritdoc />
    public async Task ExecuteAsync(LookupEmployees command, string label, RosterToolContext context,
        IEmployeeReply reply, CancellationToken ct)
    {
        using var span = ImportTelemetry.Traces.StartActivity("employees.lookup");
        System.Collections.Immutable.ImmutableArray<Employee> matches;
        try
        {
            matches = await _directory.LookupAsync(command.Numbers, ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            throw new ProcessingException(ProcessingFault.Directory, error);
        }

        var missing = context.Evidence.RecordLookup(command.Numbers, matches);
        var labels = matches.Select(employee => $"{employee.Id} — {employee.Name}")
            .Concat(missing.Select(number => $"{number} — not found"));
        context.History.Append(new(label, string.Join(", ", labels)));
        reply.ReportEmployees(matches.Select(employee => employee.Id), missing);
    }

    private readonly IEmployeeDirectory _directory;
}
