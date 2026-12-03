namespace HumanFlow.Domain.Labor;

/// <summary>Reglas de licencia anual de un país, para el legajo y los informes.</summary>
public interface ILeaveLaw
{
    string Name { get; }
    /// <summary>Unidad en que se cuentan los días de licencia anual.</summary>
    string VacationUnit { get; }
    int DefaultVacationYear(DateOnly start);
    int VacationEntitlement(DateOnly? seniorityDate, DateOnly? employmentStart, int year, IReadOnlySet<DateOnly> nonWorkingDays, int extraDays);
    int VacationDaysTaken(IEnumerable<LeaveRecord> leaves, int year, IReadOnlySet<DateOnly> nonWorkingDays);
    int CountVacationDays(DateOnly from, DateOnly toExclusive, IReadOnlySet<DateOnly> nonWorkingDays);
}

/// <summary>LCT 20.744: envuelve <see cref="ArgentinaLct"/> sin cambiar su comportamiento.</summary>
public sealed class ArgentinaLeaveLaw : ILeaveLaw
{
    public string Name => "LCT 20.744";
    public string VacationUnit => "días corridos";
    public int DefaultVacationYear(DateOnly start) => ArgentinaLct.DefaultVacationYear(start);
    public int VacationEntitlement(DateOnly? seniorityDate, DateOnly? employmentStart, int year, IReadOnlySet<DateOnly> nonWorkingDays, int extraDays)
        => ArgentinaLct.VacationEntitlement(seniorityDate, employmentStart, year, nonWorkingDays, extraDays);
    public int VacationDaysTaken(IEnumerable<LeaveRecord> leaves, int year, IReadOnlySet<DateOnly> nonWorkingDays)
        => ArgentinaLct.VacationDaysTaken(leaves, year);
    public int CountVacationDays(DateOnly from, DateOnly toExclusive, IReadOnlySet<DateOnly> nonWorkingDays)
        => toExclusive.DayNumber - from.DayNumber;
}

/// <summary>Ley 12.590 y licencias especiales de Uruguay (ver <see cref="UruguayLeave"/>).</summary>
public sealed class UruguayLeaveLaw : ILeaveLaw
{
    public string Name => "Ley 12.590 y licencias especiales";
    public string VacationUnit => "días sin domingos ni feriados";
    public int DefaultVacationYear(DateOnly start) => UruguayLeave.DefaultVacationYear(start);
    public int VacationEntitlement(DateOnly? seniorityDate, DateOnly? employmentStart, int year, IReadOnlySet<DateOnly> nonWorkingDays, int extraDays)
        => UruguayLeave.AnnualEntitlement(seniorityDate, employmentStart, year, extraDays);
    public int VacationDaysTaken(IEnumerable<LeaveRecord> leaves, int year, IReadOnlySet<DateOnly> nonWorkingDays)
        => UruguayLeave.VacationDaysTaken(leaves, year, nonWorkingDays);
    public int CountVacationDays(DateOnly from, DateOnly toExclusive, IReadOnlySet<DateOnly> nonWorkingDays)
        => UruguayLeave.CountLeaveDays(from, toExclusive, nonWorkingDays);
}

public static class LeaveLaws
{
    private static readonly ILeaveLaw Argentina = new ArgentinaLeaveLaw();
    private static readonly ILeaveLaw Uruguay = new UruguayLeaveLaw();

    /// <summary>Ley de licencias del país; null si no hay reglas cargadas.</summary>
    public static ILeaveLaw? For(string? countryCode) => countryCode?.ToUpperInvariant() switch
    {
        LeaveCompliance.Argentina => Argentina,
        LeaveCompliance.Uruguay   => Uruguay,
        _ => null
    };
}
