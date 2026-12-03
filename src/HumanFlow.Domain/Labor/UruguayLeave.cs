using HumanFlow.Domain.Employees;

namespace HumanFlow.Domain.Labor;

/// <summary>
/// Licencias de la legislación uruguaya para la actividad privada (fuentes: MTSS "Régimen de licencia" e IMPO
/// "Licencias especiales", consultadas el 03/12/2026). Fija mínimos: el convenio puede dar más, por eso todo se
/// informa como advertencia y nunca bloquea. La licencia anual se computa sin domingos ni feriados (los sábados
/// cuentan, Decreto 497/78).
/// </summary>
public static class UruguayLeave
{
    public const int AnnualBaseDays = 20;          // Ley 12.590
    public const decimal ProportionalPerMonth = 1.66m;
    public const int MinSplitPart = 10;            // fraccionamiento por convenio: dos períodos, el menor ≥ 10 días
    public const int StudyMaxStretch = 3;          // Ley 18.458: tramos de hasta 3 días, incluido el examen
    public const int StudyMinSeniorityMonths = 6;

    /// <summary>Días de licencia: lunes a sábado, sin feriados.</summary>
    public static bool IsLeaveDay(DateOnly d, IReadOnlySet<DateOnly>? nonWorkingDays)
        => d.DayOfWeek != DayOfWeek.Sunday && (nonWorkingDays is null || !nonWorkingDays.Contains(d));

    public static int CountLeaveDays(DateOnly from, DateOnly toExclusive, IReadOnlySet<DateOnly>? nonWorkingDays)
    {
        var count = 0;
        for (var d = from; d < toExclusive; d = d.AddDays(1))
            if (IsLeaveDay(d, nonWorkingDays)) count++;
        return count;
    }

    /// <summary>20 días; al quinto año +1 y luego +1 cada 4 años (años cumplidos al 31/12 del año de generación).</summary>
    public static int AnnualDaysBySeniority(DateOnly seniorityDate, int year)
    {
        var years = FullYears(seniorityDate, new DateOnly(year, 12, 31));
        return AnnualBaseDays + (years >= 5 ? 1 + (years - 5) / 4 : 0);
    }

    /// <summary>
    /// Días que genera el año <paramref name="year"/> (se gozan en el año siguiente). Si la relación empezó durante el
    /// año, corresponde lo proporcional: 1,66 días por mes completo trabajado hasta el 31/12.
    /// </summary>
    public static int AnnualEntitlement(DateOnly? seniorityDate, DateOnly? employmentStart, int year, int extraDays)
    {
        var start = employmentStart ?? seniorityDate;
        if (start is not DateOnly from) return 0;
        var jan1 = new DateOnly(year, 1, 1);
        if (from > new DateOnly(year, 12, 31)) return 0;
        if (from <= jan1) return AnnualDaysBySeniority(seniorityDate ?? from, year) + extraDays;
        var fullMonths = 12 - from.Month + (from.Day == 1 ? 1 : 0);
        return (int)Math.Round(fullMonths * ProportionalPerMonth, MidpointRounding.AwayFromZero);
    }

    /// <summary>La licencia se genera un año y se goza al siguiente: el período es el año anterior al inicio.</summary>
    public static int DefaultVacationYear(DateOnly start) => start.Year - 1;

    /// <summary>Ley 18.458: 6 días hasta 36 h semanales, 9 hasta menos de 48 h, 12 con 48 h (vacío = 48).</summary>
    public static int StudyDays(int? weeklyHours) => (weeklyHours ?? 48) switch
    {
        <= 36 => 6,
        < 48  => 9,
        _     => 12
    };

    /// <summary>Días que corresponden por ley; null si no hay plazo fijado (o el familiar no está comprendido).</summary>
    public static int? LegalDays(LeaveType type, BereavementRelation? relation, int? weeklyHours) => type switch
    {
        LeaveType.Paternity      => 3,   // día del nacimiento y los dos siguientes (a cargo del empleador)
        LeaveType.Marriage       => 3,   // Ley 18.345 art. 6
        LeaveType.Bereavement    => relation is BereavementRelation.SpouseOrPartner or BereavementRelation.Child
                                        or BereavementRelation.Parent or BereavementRelation.Sibling ? 3 : null,
        LeaveType.Maternity      => 84,  // 12 semanas (Decreto-Ley 15.084)
        LeaveType.Adoption       => 42,  // 6 semanas
        LeaveType.BloodDonation  => 1,   // Ley 16.168
        LeaveType.MedicalExam    => 1,   // Ley 17.242: un día al año
        LeaveType.DisabilityCare => 10,  // Ley 18.345 art. 10: días al año
        LeaveType.Study          => StudyDays(weeklyHours),
        _ => null
    };

    public static int VacationDaysTaken(IEnumerable<LeaveRecord> leaves, int year, IReadOnlySet<DateOnly>? nonWorkingDays)
        => leaves.Where(l => l.Type == LeaveType.Vacation && l.End is not null && (l.VacationYear ?? DefaultVacationYear(l.Start)) == year)
                 .Sum(l => CountLeaveDays(l.Start, l.End!.Value, nonWorkingDays));

    public static IReadOnlyList<string> LeaveWarnings(LeaveContext c)
    {
        var warnings = new List<string>();
        var nonWorking = c.NonWorkingDays;
        switch (c.Type)
        {
            case LeaveType.Vacation:
                VacationWarnings(c, warnings);
                break;

            case LeaveType.Study:
                if (c.EmploymentStart is DateOnly hired && c.Start < hired.AddMonths(StudyMinSeniorityMonths))
                    warnings.Add("La licencia por estudio requiere más de 6 meses de antigüedad en la empresa (Ley 18.458).");
                if (c.End is DateOnly studyEnd)
                {
                    var days = CountLeaveDays(c.Start, studyEnd, nonWorking);
                    if (days > StudyMaxStretch)
                        warnings.Add($"La licencia por estudio se otorga en tramos de hasta {StudyMaxStretch} días, incluido el examen (Ley 18.458).");
                    var year = c.Others.Where(o => o.Type == LeaveType.Study && o.End is not null && o.Start.Year == c.Start.Year)
                                       .Sum(o => CountLeaveDays(o.Start, o.End!.Value, nonWorking)) + days;
                    var allowed = StudyDays(c.WeeklyHours);
                    if (year > allowed)
                        warnings.Add($"Estudio: corresponden {allowed} días por año según la jornada y con esta se tomarían {year} (Ley 18.458).");
                }
                break;

            case LeaveType.MedicalExam:
                if (c.Others.Any(o => o.Type == LeaveType.MedicalExam && o.Start.Year == c.Start.Year))
                    warnings.Add("La licencia por exámenes médicos (PAP, mamografía) corresponde una vez al año (Ley 17.242).");
                CalendarLimit(c, warnings, "Exámenes médicos", "Ley 17.242");
                break;

            case LeaveType.Bereavement:
                if (LegalDays(c.Type, c.Relation, null) is null)
                    warnings.Add("La licencia por duelo comprende padres, hijos, cónyuge o concubino y hermanos: este familiar no está incluido (Ley 18.345 art. 7).");
                else if (c.End is DateOnly end && CountLeaveDays(c.Start, end, nonWorking) > 3)
                    warnings.Add($"Duelo: corresponden 3 días hábiles y se registran {CountLeaveDays(c.Start, end, nonWorking)} (Ley 18.345 art. 7).");
                break;

            case LeaveType.DisabilityCare:
                if (c.End is DateOnly careEnd)
                {
                    var total = c.Others.Where(o => o.Type == LeaveType.DisabilityCare && o.End is not null && o.Start.Year == c.Start.Year)
                                        .Sum(o => o.End!.Value.DayNumber - o.Start.DayNumber) + (careEnd.DayNumber - c.Start.DayNumber);
                    if (total > 10)
                        warnings.Add($"Cuidado por discapacidad: corresponden 10 días por año y con esta se tomarían {total} (Ley 18.345 art. 10).");
                }
                break;

            case LeaveType.Paternity:
                CalendarLimit(c, warnings, "Paternidad", "Ley 18.345; el subsidio del BPS por paternidad es aparte");
                break;
            case LeaveType.Marriage:
                CalendarLimit(c, warnings, "Matrimonio", "Ley 18.345 art. 6");
                break;
            case LeaveType.Maternity:
                CalendarLimit(c, warnings, "Maternidad", "Decreto-Ley 15.084");
                break;
            case LeaveType.Adoption:
                CalendarLimit(c, warnings, "Adopción", "6 semanas");
                break;
            case LeaveType.BloodDonation:
                CalendarLimit(c, warnings, "Donación de sangre", "Ley 16.168");
                break;
        }
        return warnings;
    }

    private static void VacationWarnings(LeaveContext c, List<string> warnings)
    {
        var year = c.VacationYear ?? DefaultVacationYear(c.Start);
        var nonWorking = c.NonWorkingDays;
        var deadline = new DateOnly(year + 1, 12, 31);
        if (c.Start.Year > year + 1 || c.End is DateOnly e && e.AddDays(-1) > deadline)
            warnings.Add($"La licencia anual generada en {year} debe gozarse dentro del año siguiente ({year + 1}) (Ley 12.590).");
        if (c.End is not DateOnly end) return;

        var days = CountLeaveDays(c.Start, end, nonWorking);
        var entitled = AnnualEntitlement(c.SeniorityDate, c.EmploymentStart, year, c.Terms.ExtraVacationDays);
        var parts = c.Others.Where(o => o.Type == LeaveType.Vacation && o.End is not null && (o.VacationYear ?? DefaultVacationYear(o.Start)) == year)
                            .Select(o => CountLeaveDays(o.Start, o.End!.Value, nonWorking)).ToList();
        var total = parts.Sum() + days;
        if (total > entitled)
            warnings.Add($"Licencia anual {year}: corresponden {entitled} días (sin domingos ni feriados) y con esta se tomarían {total}.");
        if (parts.Count >= 2)
            warnings.Add("La licencia anual solo puede fraccionarse en dos períodos, y solo si lo prevé un convenio colectivo.");
        else if (parts.Count == 1 && Math.Min(parts[0], days) < MinSplitPart)
            warnings.Add($"Licencia anual fraccionada: el período menor no puede ser inferior a {MinSplitPart} días, y el fraccionamiento requiere convenio colectivo.");
    }

    private static void CalendarLimit(LeaveContext c, List<string> warnings, string name, string norm)
    {
        if (c.Days is not int days || LegalDays(c.Type, c.Relation, c.WeeklyHours) is not int allowed) return;
        if (days > allowed)
            warnings.Add($"{name}: corresponden {allowed} días ({norm}) y se registran {days}.");
    }

    private static int FullYears(DateOnly from, DateOnly at)
    {
        var years = at.Year - from.Year;
        if (at < from.AddYears(years)) years--;
        return Math.Max(years, 0);
    }
}
