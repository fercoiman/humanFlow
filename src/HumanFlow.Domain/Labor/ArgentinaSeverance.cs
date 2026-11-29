using HumanFlow.Domain.Employees;

namespace HumanFlow.Domain.Labor;

public sealed record SeveranceLine(string Concept, string Article, decimal Amount, string Detail);

public sealed record SeveranceEstimate(IReadOnlyList<SeveranceLine> Lines, IReadOnlyList<string> Notes)
{
    public decimal Total => Lines.Sum(l => l.Amount);
}

public sealed record SeveranceInput
{
    public required TerminationContext Termination { get; init; }
    /// <summary>Mejor remuneración mensual, normal y habitual del último año (sin SAC, vacaciones ni horas extra).</summary>
    public required decimal BestMonthlySalary { get; init; }
    /// <summary>Tope del convenio colectivo: 3 veces el promedio de remuneraciones (art. 245). Null = sin tope.</summary>
    public decimal? ConventionCap { get; init; }
    /// <summary>Licencias del empleado, para descontar las vacaciones ya tomadas.</summary>
    public IReadOnlyList<LeaveRecord> Leaves { get; init; } = [];
    public IReadOnlySet<DateOnly> NonWorkingDays { get; init; } = ArgentinaLct.NoHolidays;
    /// <summary>Días de vacaciones adicionales del convenio.</summary>
    public int ExtraVacationDays { get; init; }
}

/// <summary>
/// Liquidación final estimada según la LCT con la Ley 27.802 (2026). Es una estimación sobre el sueldo
/// registrado: no incluye horas extra, adicionales, descuentos ni intereses.
/// </summary>
public static class ArgentinaSeverance
{
    public const decimal VizzotiFloor = 0.67m;     // art. 245: la base topeada no puede ser menor al 67%
    public const int VacationDayDivisor = 25;      // art. 155: sueldo mensual / 25 por día de vacaciones
    public const int ProtectedSalaries = 13;       // art. 182: un año de remuneraciones con SAC

    /// <summary>Años para el art. 245: años completos, más uno si la fracción supera los tres meses.</summary>
    public static int SeniorityYears(DateOnly seniorityDate, DateOnly exitDate)
    {
        var years = 0;
        while (seniorityDate.AddYears(years + 1) <= exitDate) years++;
        if (seniorityDate.AddYears(years).AddMonths(3) < exitDate) years++;
        return years;
    }

    public static SeveranceEstimate Calculate(SeveranceInput input)
    {
        var c = input.Termination;
        var exit = c.ExitDate;
        var salary = input.BestMonthlySalary;
        var lines = new List<SeveranceLine>();
        var notes = new List<string>();
        if (salary <= 0)
            return new SeveranceEstimate(lines, ["Indique la remuneración mensual para estimar la liquidación."]);

        var start = c.EmploymentStart ?? c.SeniorityDate ?? exit;
        var seniority = c.SeniorityDate ?? start;
        var daysInMonth = DateTime.DaysInMonth(exit.Year, exit.Month);
        void Add(string concept, string article, decimal amount, string detail)
        {
            if (amount > 0) lines.Add(new SeveranceLine(concept, article, Math.Round(amount, 2), detail));
        }

        // ── Liquidación final: corresponde en toda extinción ──
        var monthStart = new DateOnly(exit.Year, exit.Month, 1);
        var workedFrom = start > monthStart ? start : monthStart;
        var workedDays = exit.DayNumber - workedFrom.DayNumber + 1;
        Add("Días trabajados del mes", "art. 128", salary / daysInMonth * workedDays, $"{workedDays} de {daysInMonth} días");

        var semesterStart = exit.Month <= 6 ? new DateOnly(exit.Year, 1, 1) : new DateOnly(exit.Year, 7, 1);
        var semesterEnd   = exit.Month <= 6 ? new DateOnly(exit.Year, 6, 30) : new DateOnly(exit.Year, 12, 31);
        var semesterDays  = semesterEnd.DayNumber - semesterStart.DayNumber + 1;
        var sacFrom = start > semesterStart ? start : semesterStart;
        var sacDays = exit.DayNumber - sacFrom.DayNumber + 1;
        Add("SAC proporcional", "art. 123", salary / 2 * sacDays / semesterDays, $"{sacDays} de {semesterDays} días del semestre");

        var pendingVacation = PendingVacationDays(input, start, seniority);
        var vacationPay = salary / VacationDayDivisor * pendingVacation;
        Add("Vacaciones no gozadas", "art. 156", vacationPay, $"{pendingVacation:0.##} días proporcionales de {exit.Year}");
        Add("SAC sobre vacaciones no gozadas", "art. 121", vacationPay / 12, "1/12");

        // ── Despido sin justa causa ──
        var probation = ArgentinaLctTermination.InProbation(c);
        if (c.ExitType == ExitType.Involuntary && probation)
            notes.Add("En período de prueba no corresponden indemnización por antigüedad, preaviso ni integración (Ley 27.802).");

        if (c.ExitType == ExitType.Involuntary && !probation)
        {
            var years = Math.Max(1, SeniorityYears(seniority, exit));
            var base245 = salary;
            var baseDetail = "";
            if (input.ConventionCap is decimal cap && cap > 0 && salary > cap)
            {
                base245 = Math.Max(cap, salary * VizzotiFloor);
                baseDetail = base245 == cap ? " (tope de convenio)" : " (piso del 67% sobre el tope)";
            }
            Add("Indemnización por antigüedad", "art. 245", base245 * years,
                $"{years} {(years == 1 ? "año" : "años")} × {base245:N2}{baseDetail}");

            var months = ArgentinaLctTermination.EmployerNoticeMonths(c.SeniorityDate, exit);
            var notice = 0m;
            var noticeDetail = $"{months} {(months == 1 ? "mes" : "meses")} sin preaviso";
            if (c.NoticeDate is not DateOnly notified)
                notice = salary * months;
            else
            {
                var fulfilled = notified.AddMonths(months);
                if (exit < fulfilled)
                {
                    var total = fulfilled.DayNumber - notified.DayNumber;
                    var missing = fulfilled.DayNumber - exit.DayNumber;
                    notice = salary * months * missing / total;
                    noticeDetail = $"{missing} de {total} días de preaviso no cumplidos";
                }
            }
            Add("Indemnización sustitutiva de preaviso", "art. 232", notice, noticeDetail);
            Add("SAC sobre preaviso", "art. 121", notice / 12, "1/12");

            if (c.NoticeDate is null && exit.Day < daysInMonth)
            {
                var remaining = daysInMonth - exit.Day;
                var integration = salary / daysInMonth * remaining;
                Add("Integración del mes de despido", "art. 233", integration, remaining == 1 ? "1 día hasta fin de mes" : $"{remaining} días hasta fin de mes");
                Add("SAC sobre integración", "art. 121", integration / 12, "1/12");
            }
        }

        // ── Agravante por maternidad o matrimonio (no son acumulables) ──
        if (c.ExitType is ExitType.Involuntary or ExitType.DismissalForCause)
        {
            var reason = ArgentinaLctTermination.MaternityProtection(c) is not null ? "maternidad"
                       : ArgentinaLctTermination.MarriageProtection(c) is not null ? "matrimonio" : null;
            if (reason is not null)
            {
                Add($"Indemnización agravada por {reason}", "art. 182", salary * ProtectedSalaries, "un año de remuneraciones (13 sueldos)");
                if (c.ExitType == ExitType.DismissalForCause)
                    notes.Add("La indemnización agravada corresponde si no se acredita la justa causa invocada.");
            }
        }

        if (c.ExitType == ExitType.DismissalForCause)
            notes.Add("Con justa causa acreditada solo corresponde la liquidación final; si la causa no se acredita, corresponden además antigüedad, preaviso e integración (art. 242).");

        notes.Add("Estimación sobre el sueldo registrado: no incluye horas extra, adicionales, descuentos ni intereses. Los días trabajados pueden estar ya liquidados en la nómina.");
        return new SeveranceEstimate(lines, notes);
    }

    /// <summary>Vacaciones proporcionales al tiempo trabajado en el año del egreso, menos las ya tomadas (arts. 153 y 156).</summary>
    private static decimal PendingVacationDays(SeveranceInput input, DateOnly start, DateOnly seniority)
    {
        var exit = input.Termination.ExitDate;
        var jan1 = new DateOnly(exit.Year, 1, 1);
        var from = start > jan1 ? start : jan1;
        decimal days;
        if (ArgentinaLct.WorkedLessThanHalfYear(start, exit.Year, input.NonWorkingDays))
            days = ArgentinaLct.CountWorkingDays(from, exit.AddDays(1), input.NonWorkingDays) / 20m;
        else
        {
            var entitled = ArgentinaLct.VacationDaysBySeniority(seniority, exit.Year) + input.ExtraVacationDays;
            var daysInYear = DateTime.IsLeapYear(exit.Year) ? 366 : 365;
            days = entitled * (exit.DayNumber - from.DayNumber + 1) / (decimal)daysInYear;
        }
        var taken = ArgentinaLct.VacationDaysTaken(input.Leaves, exit.Year);
        return Math.Round(Math.Max(0, days - taken), 2);
    }
}
