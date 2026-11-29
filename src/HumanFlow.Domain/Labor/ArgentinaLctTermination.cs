using HumanFlow.Domain.Employees;

namespace HumanFlow.Domain.Labor;

/// <summary>Licencia del empleado vista desde la desvinculación (protecciones por maternidad, matrimonio y enfermedad).</summary>
public sealed record TerminationLeave(LeaveType Type, DateOnly Start, DateOnly? End, DateOnly? ExpectedBirthDate);

public sealed record TerminationContext
{
    public required ExitType ExitType { get; init; }
    public required DateOnly ExitDate { get; init; }
    /// <summary>Fecha en que se notificó el preaviso o la renuncia.</summary>
    public DateOnly? NoticeDate { get; init; }
    public DateOnly? SeniorityDate { get; init; }
    /// <summary>Inicio de la relación laboral vigente (ingreso o último reingreso).</summary>
    public DateOnly? EmploymentStart { get; init; }
    /// <summary>Es un reingreso: el período de prueba no puede usarse dos veces con el mismo trabajador.</summary>
    public bool IsRehire { get; init; }
    public bool HasFamilyDependents { get; init; }
    public IReadOnlyList<TerminationLeave> Leaves { get; init; } = [];
}

/// <summary>Información a mostrar y advertencias que requieren motivo para registrar igual.</summary>
public sealed record TerminationAssessment(IReadOnlyList<string> Info, IReadOnlyList<string> Warnings)
{
    public static readonly TerminationAssessment None = new([], []);
}

public static class TerminationCompliance
{
    public static TerminationAssessment Assess(string? countryCode, TerminationContext c)
        => LeaveCompliance.AppliesArgentineLaw(countryCode) ? ArgentinaLctTermination.Assess(c) : TerminationAssessment.None;
}

/// <summary>
/// Extinción del contrato según la LCT 20.744 con la Ley 27.802 (2026): período de prueba, preaviso,
/// formas de la renuncia y del despido, y protecciones especiales. No calcula indemnizaciones.
/// </summary>
public static class ArgentinaLctTermination
{
    public const int ProbationMonths       = 6;   // art. 92 bis (Ley 27.802)
    public const int EmployeeNoticeDays    = 15;  // art. 231 a)
    public const int MarriageMonthsBefore  = 3;   // art. 181
    public const int MarriageMonthsAfter   = 6;

    /// <summary>Fin del período de prueba, o null si no corresponde (reingreso o sin fecha de ingreso).</summary>
    public static DateOnly? ProbationEnd(TerminationContext c)
        => !c.IsRehire && c.EmploymentStart is DateOnly start ? start.AddMonths(ProbationMonths) : null;

    public static bool InProbation(TerminationContext c)
        => ProbationEnd(c) is DateOnly end && c.ExitDate < end;

    /// <summary>Preaviso del empleador: 1 mes con menos de 5 años de antigüedad, 2 meses con 5 o más (art. 231 b).</summary>
    public static int EmployerNoticeMonths(DateOnly? seniorityDate, DateOnly exitDate)
        => seniorityDate is DateOnly s && exitDate >= s.AddYears(5) ? 2 : 1;

    public static TerminationAssessment Assess(TerminationContext c)
    {
        var info = new List<string>();
        var warnings = new List<string>();
        var probation = InProbation(c);

        if (probation)
            info.Add($"En período de prueba hasta el {ProbationEnd(c):dd/MM/yyyy}: no corresponde preaviso, integración del mes ni indemnización por antigüedad (arts. 92 bis, 231 y 245, Ley 27.802).");
        else if (c.IsRehire)
            info.Add("Es un reingreso: no corresponde un nuevo período de prueba (art. 92 bis).");

        switch (c.ExitType)
        {
            case ExitType.Involuntary:
                if (!probation) CheckEmployerNotice(c, info, warnings);
                break;
            case ExitType.DismissalForCause:
                info.Add("El despido debe comunicarse por escrito expresando la causa (art. 243); si la causa no se acredita, corresponden preaviso e indemnización (art. 242).");
                break;
            case ExitType.Voluntary:
                if (!probation)
                    info.Add("El trabajador debe preavisar con 15 días (art. 231 a). La renuncia debe formalizarse por telegrama o ante la autoridad laboral (art. 240).");
                else
                    info.Add("La renuncia debe formalizarse por telegrama o ante la autoridad laboral (art. 240).");
                if (!probation && c.NoticeDate is DateOnly n && c.ExitDate.DayNumber - n.DayNumber < EmployeeNoticeDays)
                    info.Add($"La renuncia se notificó con {c.ExitDate.DayNumber - n.DayNumber} día(s) de anticipación; el preaviso del trabajador es de 15 días.");
                break;
            case ExitType.Abandonment:
                info.Add("El abandono de trabajo requiere una intimación fehaciente previa a retomar tareas (art. 244).");
                break;
            case ExitType.MutualAgreement:
                info.Add("La extinción por mutuo acuerdo debe formalizarse por escritura pública o ante la autoridad laboral (art. 241).");
                break;
        }

        if (c.ExitType is ExitType.Involuntary or ExitType.DismissalForCause)
            CheckProtections(c, warnings);

        return new TerminationAssessment(info, warnings);
    }

    private static void CheckEmployerNotice(TerminationContext c, List<string> info, List<string> warnings)
    {
        var months = EmployerNoticeMonths(c.SeniorityDate, c.ExitDate);
        var seniority = months == 2 ? "5 años o más" : "menos de 5 años";
        info.Add($"Corresponde preaviso de {MonthsText(months)} por antigüedad de {seniority} (art. 231).");

        if (c.NoticeDate is not DateOnly notified)
        {
            warnings.Add($"No se registró la fecha de notificación del preaviso: si no se otorgó, corresponde la indemnización sustitutiva de {MonthsText(months)} (art. 232).");
            return;
        }
        var fulfilled = notified.AddMonths(months);
        if (c.ExitDate < fulfilled)
            warnings.Add($"El preaviso notificado el {notified:dd/MM/yyyy} se cumple el {fulfilled:dd/MM/yyyy} y el egreso es anterior: "
                       + "corresponde indemnización sustitutiva por el período faltante (art. 232).");
    }

    private static string MonthsText(int n) => n == 1 ? "1 mes" : $"{n} meses";

    private static void CheckProtections(TerminationContext c, List<string> warnings)
    {
        // Maternidad: presunción de despido por embarazo o maternidad (art. 178)
        foreach (var birth in c.Leaves.Where(l => l.Type == LeaveType.Maternity && l.ExpectedBirthDate is not null)
                                      .Select(l => l.ExpectedBirthDate!.Value).Distinct())
        {
            var from = birth.AddMonths(-7).AddDays(-15);
            var to   = birth.AddMonths(7).AddDays(15);
            if (c.ExitDate >= from && c.ExitDate <= to)
                warnings.Add($"Despido dentro del período de protección por maternidad ({from:dd/MM/yyyy} al {to:dd/MM/yyyy}): se presume que es por embarazo o maternidad "
                           + "y corresponde una indemnización agravada de un año de remuneraciones (arts. 178 y 182).");
        }

        // Matrimonio: 3 meses antes y 6 después (art. 181)
        foreach (var marriage in c.Leaves.Where(l => l.Type == LeaveType.Marriage).Select(l => l.Start).Distinct())
        {
            var from = marriage.AddMonths(-MarriageMonthsBefore);
            var to   = marriage.AddMonths(MarriageMonthsAfter);
            if (c.ExitDate >= from && c.ExitDate <= to)
                warnings.Add($"Despido dentro del período de protección por matrimonio ({from:dd/MM/yyyy} al {to:dd/MM/yyyy}): se presume que es por causa del matrimonio "
                           + "y corresponde una indemnización agravada de un año de remuneraciones (arts. 181 y 182).");
        }

        // Enfermedad inculpable: despido durante el período pago (art. 213)
        if (c.ExitType == ExitType.Involuntary)
        {
            foreach (var sick in c.Leaves.Where(l => l.Type == LeaveType.Sickness && l.Start <= c.ExitDate
                                                     && (l.End is null || l.End > c.ExitDate)))
            {
                var paidUntil = ArgentinaLct.SicknessPaidUntil(c.SeniorityDate, sick.Start, c.HasFamilyDependents);
                if (c.ExitDate < paidUntil)
                    warnings.Add($"Despido durante una licencia por enfermedad inculpable: se deben los salarios hasta el alta o hasta el fin del período pago ({paidUntil:dd/MM/yyyy}), "
                               + "además de las indemnizaciones (art. 213).");
            }
        }
    }
}
