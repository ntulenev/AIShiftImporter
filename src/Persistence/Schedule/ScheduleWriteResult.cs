using System.Diagnostics.CodeAnalysis;
using AIShiftImporter.Models;

namespace AIShiftImporter.Persistence;

/// <summary>Distinguishes a provisional batch insert from a conflicting employee assignment.</summary>
public sealed class ScheduleWriteResult
{
    private ScheduleWriteResult(EmployeeNumber? employee) => Employee = employee;

    /// <summary>Identifies the employee whose existing assignment prevented insertion.</summary>
    /// <param name="employee">Employee with an overlapping shift.</param>
    public static ScheduleWriteResult Overlap(EmployeeNumber employee) =>
        new(employee ?? throw new ArgumentNullException(nameof(employee)));

    /// <summary>Gets the provisional success result before the enclosing transaction commits.</summary>
    public static ScheduleWriteResult Inserted { get; } = new(null);

    /// <summary>Gets whether an overlap prevented the whole insert.</summary>
    [MemberNotNullWhen(true, nameof(Employee))]
    public bool HasOverlap => Employee is not null;

    /// <summary>Gets the employee involved in the overlap.</summary>
    public EmployeeNumber? Employee { get; }
}
