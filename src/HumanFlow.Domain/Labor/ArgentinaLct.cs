using HumanFlow.Domain.Employees;

namespace HumanFlow.Domain.Labor;

/// <summary>Otra licencia del empleado, para controles acumulados (saldo de vacaciones, tope de examen).</summary>
public sealed record LeaveRecord(LeaveType Type, DateOnly Start, DateOnly? End, int? VacationYear);

/// <summary>Licencia a controlar contra la legislación laboral del país del tenant.</summary>
public sealed record LeaveContext
{
    public required LeaveType Type { get; init; }
    public required DateOnly Start { get; init; }
    public DateOnly? ExpectedReturn { get; init; }
    public DateOnly? Return { get; init; }
    public BereavementRelation? Relation { get; init; }
    public DateOnly? ExpectedBirthDate { get; init; }
    /// <summary>Período vacacional al que se imputa; null = el que corresponde por la fecha de inicio.</summary>
    public int? VacationYear { get; init; }
    /// <summary>Alta de una licencia nueva (controla el plazo de notificación).</summary>
    public bool IsNew { get; init; }
    public required DateOnly Today { get; init; }
    public DateOnly? SeniorityDate { get; init; }
    /// <summary>Inicio de la relación laboral vigente (ingreso o último reingreso).</summary>
    public DateOnly? EmploymentStart { get; init; }
    public bool HasFamilyDependents { get; init; }
    /// <summary>Horas semanales de la jornada (null = jornada completa); define los días de estudio en Uruguay.</summary>
    public int? WeeklyHours { get; init; }
    public IReadOnlyList<LeaveRecord> Others { get; init; } = [];
    /// <summary>Feriados y días no trabajados del calendario del tenant.</summary>
    public IReadOnlySet<DateOnly> NonWorkingDays { get; init; } = ArgentinaLct.NoHolidays;
    /// <summary>Convenio colectivo del tenant: mejora los plazos legales.</summary>
    public ConventionTerms Terms { get; init; } = ConventionTerms.Law;

    /// <summary>Fin exclusivo: la reincorporación real o, si no hay, la prevista.</summary>
    public DateOnly? End => Return ?? ExpectedReturn;
    public int? Days => End is DateOnly e ? e.DayNumber - Start.DayNumber : null;
}

/// <summary>Elige las reglas según el país del tenant. Sin reglas para el país, no hay advertencias.</summary>
public static class LeaveCompliance
{
    public const string Argentina = "AR";
    public const string Uruguay = "UY";

    public static bool AppliesArgentineLaw(string? countryCode)
        => string.Equals(countryCode, Argentina, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Warnings(string? countryCode, LeaveContext c)
        => AppliesArgentineLaw(countryCode) ? ArgentinaLct.LeaveWarnings(c)
         : string.Equals(countryCode, Uruguay, StringComparison.OrdinalIgnoreCase) ? UruguayLeave.LeaveWarnings(c)
         : [];
}

/// <summary>
/// Licencias de la Ley de Contrato de Trabajo 20.744, con las modificaciones de la Ley 27.802 (2026).
/// La LCT fija mínimos: el convenio colectivo o la empresa pueden otorgar más, por eso todo se informa
/// como advertencia y nunca bloquea. Días hábiles: lunes a viernes, sin los feriados del calendario del tenant.
/// </summary>
public static class ArgentinaLct
{
    public static readonly IReadOnlySet<DateOnly> NoHolidays = new HashSet<DateOnly>();

    public const int VacationMinSegment   = 7;   // art. 154, fraccionamiento (Ley 27.802)
    public const int VacationNoticeDays   = 30;  // art. 154, notificación (Ley 27.802)
    public const int StudyDaysPerYear     = 10;  // art. 158 e)
    public const int MaternityDays        = 90;  // art. 177
    public const int MaternityMaxPreBirth = 45;
    public const int MaternityMinPreBirth = 30;

    // ── Vacaciones (arts. 150–154) ───────────────────────────────

    /// <summary>Días corridos según la antigüedad al 31/12 del año de las vacaciones (art. 150).</summary>
    public static int VacationDaysBySeniority(DateOnly seniorityDate, int year)
    {
        var dec31 = new DateOnly(year, 12, 31);
        if (dec31 > seniorityDate.AddYears(20)) return 35;
        if (dec31 > seniorityDate.AddYears(10)) return 28;
        if (dec31 > seniorityDate.AddYears(5))  return 21;
        return 14;
    }

    /// <summary>
    /// Días que corresponden en el período. Si en el año no trabajó la mitad de los días hábiles,
    /// corresponde un día cada veinte trabajados (art. 153).
    /// </summary>
    public static int VacationEntitlement(DateOnly? seniorityDate, DateOnly? employmentStart, int year,
                                          IReadOnlySet<DateOnly>? nonWorkingDays = null, int extraDays = 0)
    {
        var start = employmentStart ?? seniorityDate;
        if (start is not DateOnly from) return 0;
        var jan1     = new DateOnly(year, 1, 1);
        var nextJan1 = new DateOnly(year + 1, 1, 1);
        if (from >= nextJan1) return 0;

        var byLaw = VacationDaysBySeniority(seniorityDate ?? from, year) + extraDays;
        if (from <= jan1) return byLaw;
        var worked = CountWorkingDays(from, nextJan1, nonWorkingDays);
        var total  = CountWorkingDays(jan1, nextJan1, nonWorkingDays);
        return worked * 2 >= total ? byLaw : worked / 20;
    }

    public static bool WorkedLessThanHalfYear(DateOnly? employmentStart, int year, IReadOnlySet<DateOnly>? nonWorkingDays = null)
    {
        if (employmentStart is not DateOnly from) return false;
        var jan1 = new DateOnly(year, 1, 1);
        var nextJan1 = new DateOnly(year + 1, 1, 1);
        return from > jan1 && from < nextJan1
            && CountWorkingDays(from, nextJan1, nonWorkingDays) * 2 < CountWorkingDays(jan1, nextJan1, nonWorkingDays);
    }

    /// <summary>Las vacaciones comienzan el lunes, o el primer día hábil de esa semana si el lunes es feriado (art. 151).</summary>
    public static bool IsValidVacationStart(DateOnly start, IReadOnlySet<DateOnly>? nonWorkingDays = null)
    {
        var day = start.AddDays(-(((int)start.DayOfWeek + 6) % 7)); // lunes de esa semana
        while (!IsWorkingDay(day, nonWorkingDays) && day < start) day = day.AddDays(1);
        return day == start && IsWorkingDay(start, nonWorkingDays);
    }

    /// <summary>Período vacacional por la fecha de inicio: octubre a diciembre y mayo a septiembre son del año; enero a abril, del anterior.</summary>
    public static int DefaultVacationYear(DateOnly start) => start.Month <= 4 ? start.Year - 1 : start.Year;

    /// <summary>Temporada legal: del 1/10 al 30/4 (art. 154).</summary>
    public static bool InVacationSeason(DateOnly d) => d.Month >= 10 || d.Month <= 4;

    public static int VacationDaysTaken(IEnumerable<LeaveRecord> leaves, int year)
        => leaves.Where(l => l.Type == LeaveType.Vacation && l.End is not null
                             && (l.VacationYear ?? DefaultVacationYear(l.Start)) == year)
                 .Sum(l => l.End!.Value.DayNumber - l.Start.DayNumber);

    // ── Licencias especiales (art. 158) y enfermedad (art. 208) ──

    /// <summary>Días que corresponden con el convenio del tenant (nunca menos que la ley); null si no hay plazo fijado.</summary>
    public static int? EntitledDays(LeaveType type, BereavementRelation? relation, ConventionTerms terms)
    {
        var legal = LegalDays(type, relation);
        int? convention = type switch
        {
            LeaveType.Paternity   => terms.BirthDays,
            LeaveType.Marriage    => terms.MarriageDays,
            LeaveType.Study       => terms.StudyDaysPerExam,
            LeaveType.Bereavement => relation == BereavementRelation.Sibling ? terms.BereavementSiblingDays
                                   : legal is not null ? terms.BereavementCloseDays : null,
            _ => null
        };
        return legal is int l ? Math.Max(l, convention ?? l) : null;
    }

    /// <summary>Días corridos de ley para las licencias especiales; null si la ley no fija un plazo.</summary>
    public static int? LegalDays(LeaveType type, BereavementRelation? relation) => type switch
    {
        LeaveType.Paternity   => 2,   // art. 158 a) nacimiento de hijo
        LeaveType.Marriage    => 10,  // art. 158 b)
        LeaveType.Study       => 2,   // art. 158 e) por examen
        LeaveType.Maternity   => MaternityDays,
        LeaveType.Bereavement => relation switch
        {
            BereavementRelation.SpouseOrPartner or BereavementRelation.Child or BereavementRelation.Parent => 3, // art. 158 c)
            BereavementRelation.Sibling => 1,                                                                    // art. 158 d)
            _ => null
        },
        _ => null
    };

    /// <summary>Meses pagos por enfermedad inculpable: 3 o 6 según la antigüedad, el doble con cargas de familia (art. 208).</summary>
    public static int SicknessPaidMonths(DateOnly? seniorityDate, DateOnly start, bool hasFamilyDependents)
    {
        var months = seniorityDate is DateOnly s && start >= s.AddYears(5) ? 6 : 3;
        return hasFamilyDependents ? months * 2 : months;
    }

    public static DateOnly SicknessPaidUntil(DateOnly? seniorityDate, DateOnly start, bool hasFamilyDependents)
        => start.AddMonths(SicknessPaidMonths(seniorityDate, start, hasFamilyDependents));

    // ── Advertencias ─────────────────────────────────────────────

    public static IReadOnlyList<string> LeaveWarnings(LeaveContext c)
    {
        var w = new List<string>();
        switch (c.Type)
        {
            case LeaveType.Vacation:    CheckVacation(c, w); break;
            case LeaveType.Paternity:   CheckLegalDays(c, "art. 158 a", "nacimiento de hijo", w); CheckWorkingDay(c, w); break;
            case LeaveType.Marriage:    CheckLegalDays(c, "art. 158 b", "matrimonio", w); break;
            case LeaveType.Bereavement: CheckBereavement(c, w); break;
            case LeaveType.Study:       CheckStudy(c, w); break;
            case LeaveType.Maternity:   CheckMaternity(c, w); break;
            case LeaveType.Sickness:    CheckSickness(c, w); break;
        }
        return w;
    }

    private static void CheckVacation(LeaveContext c, List<string> w)
    {
        var year = c.VacationYear ?? DefaultVacationYear(c.Start);
        var entitled = VacationEntitlement(c.SeniorityDate, c.EmploymentStart, year, c.NonWorkingDays, c.Terms.ExtraVacationDays);
        if (c.Days is int days)
        {
            var taken = VacationDaysTaken(c.Others, year) + days;
            if (taken > entitled)
            {
                var basis = WorkedLessThanHalfYear(c.EmploymentStart, year, c.NonWorkingDays) ? "arts. 150 y 153" : "art. 150";
                if (c.Terms.ExtraVacationDays > 0) basis += $", más {DaysText(c.Terms.ExtraVacationDays)} del {c.Terms.Label}";
                w.Add($"Con esta licencia se toman {DaysText(taken)} de vacaciones del período {year} y corresponden {entitled} ({basis}). "
                    + "Los días adicionales solo corresponden si los otorga la empresa.");
            }
            if (days < VacationMinSegment && entitled >= VacationMinSegment)
                w.Add("Cada tramo de vacaciones debe ser de al menos 7 días corridos (art. 154, Ley 27.802).");
        }
        else
            w.Add($"Indique la reincorporación prevista para controlar el saldo: en el período {year} corresponden {DaysText(entitled)} (art. 150).");

        if (!InVacationSeason(c.Start))
            w.Add("Las vacaciones se otorgan entre el 1/10 y el 30/4; fuera de ese período requieren acuerdo de partes (art. 154).");
        if (!IsValidVacationStart(c.Start, c.NonWorkingDays))
            w.Add("Las vacaciones deben comenzar un lunes, o el día hábil siguiente si el lunes es feriado (art. 151).");
        if (c.IsNew && c.Start.DayNumber - c.Today.DayNumber < VacationNoticeDays)
            w.Add("Las vacaciones deben notificarse con al menos 30 días de anticipación (art. 154, Ley 27.802).");
    }

    private static void CheckBereavement(LeaveContext c, List<string> w)
    {
        if (c.Relation is null)
        {
            w.Add("Indique el parentesco: por ley corresponden 3 días por cónyuge o conviviente, hijos o padres y 1 día por hermano (art. 158).");
            return;
        }
        if (LegalDays(LeaveType.Bereavement, c.Relation) is not int legal)
        {
            w.Add("El parentesco no está contemplado en el art. 158: la licencia depende del convenio o de la empresa.");
            return;
        }
        CheckLegalDays(c, legal == 1 ? "art. 158 d" : "art. 158 c", "fallecimiento", w);
        CheckWorkingDay(c, w);
    }

    private static void CheckStudy(LeaveContext c, List<string> w)
    {
        CheckLegalDays(c, "art. 158 e", "examen", w);
        if (c.Days is not int days) return;
        var yearTotal = days + c.Others
            .Where(o => o.Type == LeaveType.Study && o.Start.Year == c.Start.Year && o.End is not null)
            .Sum(o => o.End!.Value.DayNumber - o.Start.DayNumber);
        var yearCap = Math.Max(StudyDaysPerYear, c.Terms.StudyDaysPerYear ?? StudyDaysPerYear);
        if (yearTotal > yearCap)
            w.Add($"Con esta licencia se toman {DaysText(yearTotal)} por examen en {c.Start.Year}; "
                + (yearCap == StudyDaysPerYear
                    ? "el máximo legal es de 10 por año calendario (art. 158 e)."
                    : $"el máximo es de {yearCap} por año calendario ({c.Terms.Label}; ley: 10, art. 158 e)."));
    }

    private static void CheckMaternity(LeaveContext c, List<string> w)
    {
        if (c.ExpectedBirthDate is not DateOnly birth)
            w.Add("Indique la fecha probable de parto para controlar la licencia por maternidad (art. 177).");
        else
        {
            var pre = birth.DayNumber - c.Start.DayNumber;
            if (pre > MaternityMaxPreBirth)
                w.Add($"La licencia comienza {DaysText(pre)} antes de la fecha probable de parto; el período previo es de hasta 45 días (art. 177).");
            else if (pre < MaternityMinPreBirth)
                w.Add("La licencia debe comenzar al menos 30 días antes de la fecha probable de parto: la trabajadora no puede trabajar en ese período (art. 177).");
        }
        if (c.Days is int days && days < MaternityDays)
            w.Add($"La licencia por maternidad es de 90 días (art. 177); se registran {DaysText(days)}.");
        else if (c.Days is null)
            w.Add("Indique la reincorporación prevista: la licencia por maternidad es de 90 días (art. 177).");
    }

    private static void CheckSickness(LeaveContext c, List<string> w)
    {
        if (c.End is not DateOnly end) return;
        var months = SicknessPaidMonths(c.SeniorityDate, c.Start, c.HasFamilyDependents);
        var until = c.Start.AddMonths(months);
        if (end > until)
            w.Add($"Supera el período pago por enfermedad inculpable: {months} meses, hasta el {until:dd/MM/yyyy} (art. 208). "
                + "Desde esa fecha corre la reserva del puesto por un año, sin goce de haberes (art. 211).");
    }

    private static void CheckLegalDays(LeaveContext c, string article, string label, List<string> w)
    {
        if (LegalDays(c.Type, c.Relation) is not int legal || EntitledDays(c.Type, c.Relation, c.Terms) is not int entitled) return;
        var source = entitled == legal ? article : $"{c.Terms.Label}; ley: {legal}, {article}";
        var extraBy = entitled == legal ? "el convenio o la empresa" : "la empresa";
        if (c.Days is not int days)
        {
            w.Add($"Indique la reincorporación prevista: por {label} corresponden {DaysText(entitled)} corridos ({source}).");
            return;
        }
        if (days < entitled)
            w.Add($"La licencia por {label} es de {DaysText(entitled)} corridos ({source}); se registran {days}.");
        else if (days > entitled)
            w.Add($"La licencia por {label} es de {DaysText(entitled)} corridos ({source}); los {DaysText(days - entitled)} adicionales solo corresponden si los otorga {extraBy}.");
    }

    /// <summary>Nacimiento y fallecimiento deben incluir al menos un día hábil (art. 160).</summary>
    private static void CheckWorkingDay(LeaveContext c, List<string> w)
    {
        if (c.End is DateOnly end && end > c.Start && CountWorkingDays(c.Start, end, c.NonWorkingDays) == 0)
            w.Add("La licencia debe incluir al menos un día hábil (art. 160).");
    }

    /// <summary>Días de lunes a viernes en [from, toExclusive).</summary>
    public static int CountWeekdays(DateOnly from, DateOnly toExclusive) => CountWorkingDays(from, toExclusive, null);

    public static bool IsWorkingDay(DateOnly d, IReadOnlySet<DateOnly>? nonWorkingDays)
        => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && nonWorkingDays?.Contains(d) != true;

    /// <summary>Días hábiles en [from, toExclusive): lunes a viernes que no son feriados del tenant.</summary>
    public static int CountWorkingDays(DateOnly from, DateOnly toExclusive, IReadOnlySet<DateOnly>? nonWorkingDays)
    {
        var count = 0;
        for (var d = from; d < toExclusive; d = d.AddDays(1))
            if (IsWorkingDay(d, nonWorkingDays)) count++;
        return count;
    }

    private static string DaysText(int n) => n == 1 ? "1 día" : $"{n} días";
}
