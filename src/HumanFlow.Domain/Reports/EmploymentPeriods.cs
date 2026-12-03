namespace HumanFlow.Domain.Reports;

/// <summary>Tramo en que el empleado estuvo empleado. <c>End</c> null = sigue empleado.</summary>
public sealed record EmploymentPeriod(DateOnly Start, DateOnly? End);

/// <summary>Períodos de empleo de un legajo: alta y reingresos frente a las bajas.</summary>
public static class EmploymentPeriods
{
    /// <summary>
    /// Cada inicio (alta y reingresos) se cierra con la primera baja posterior y anterior al siguiente inicio.
    /// Si un reingreso no tiene una baja previa registrada (datos viejos), el tramo anterior cierra el día antes.
    /// </summary>
    public static IReadOnlyList<EmploymentPeriod> Build(DateOnly? hireDate, IEnumerable<DateOnly> rehireDates, IEnumerable<DateOnly> exitDates)
    {
        var starts = rehireDates.Concat(hireDate is DateOnly h ? [h] : []).Distinct().Order().ToList();
        var exits = exitDates.Distinct().Order().ToList();
        var periods = new List<EmploymentPeriod>(starts.Count);
        for (var i = 0; i < starts.Count; i++)
        {
            DateOnly? next = i + 1 < starts.Count ? starts[i + 1] : null;
            var exit = exits.Where(e => e >= starts[i] && (next is null || e < next)).Select(e => (DateOnly?)e).FirstOrDefault();
            periods.Add(new EmploymentPeriod(starts[i], exit ?? next?.AddDays(-1)));
        }
        return periods;
    }

    /// <summary>Empleado en la fecha; el día de egreso todavía cuenta.</summary>
    public static bool IsActiveOn(IReadOnlyList<EmploymentPeriod> periods, DateOnly date)
        => periods.Any(p => p.Start <= date && (p.End is null || date <= p.End));
}
