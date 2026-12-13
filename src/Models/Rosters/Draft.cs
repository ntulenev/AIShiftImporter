namespace AIShiftImporter.Models;

/// <summary>Raw shift values retained for review, including incomplete or invalid data.</summary>
public sealed record Draft
{
    /// <summary>Preserves the position of missing values using empty editor fields.</summary>
    /// <param name="employeeId">Personnel number.</param>
    /// <param name="date">Local start date.</param>
    /// <param name="start">Local start time.</param>
    /// <param name="end">Local end time, possibly on the next day.</param>
    public Draft(string? employeeId, string? date, string? start, string? end)
    {
        EmployeeId = employeeId ?? string.Empty;
        Date = date ?? string.Empty;
        Start = start ?? string.Empty;
        End = end ?? string.Empty;
    }

    /// <summary>Gets the submitted employee number.</summary>
    public string EmployeeId { get; init; }

    /// <summary>Gets the submitted date.</summary>
    public string Date { get; init; }

    /// <summary>Gets the submitted start time.</summary>
    public string Start { get; init; }

    /// <summary>Gets the submitted end time.</summary>
    public string End { get; init; }
}
