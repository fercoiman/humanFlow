using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Labor;

/// <summary>
/// Condiciones del convenio colectivo (o de la empresa) que mejoran los mínimos de la LCT.
/// Null en un plazo = rige el de la ley.
/// </summary>
public sealed record ConventionTerms
{
    public static readonly ConventionTerms Law = new();

    public const int MinProbationMonths = 6;   // art. 92 bis (Ley 27.802)
    public const int MaxProbationMonths = 12;

    public string? Name { get; init; }
    public int ProbationMonths { get; init; } = MinProbationMonths;
    public int? BirthDays { get; init; }
    public int? MarriageDays { get; init; }
    public int? BereavementCloseDays { get; init; }
    public int? BereavementSiblingDays { get; init; }
    public int? StudyDaysPerExam { get; init; }
    public int? StudyDaysPerYear { get; init; }
    /// <summary>Días de vacaciones adicionales a los del art. 150.</summary>
    public int ExtraVacationDays { get; init; }
    /// <summary>Tope del art. 245: 3 veces el promedio de remuneraciones del convenio.</summary>
    public decimal? SeveranceCap { get; init; }

    public string Label => string.IsNullOrWhiteSpace(Name) ? "convenio" : $"convenio {Name.Trim()}";

    /// <summary>Errores de carga: el convenio solo puede mejorar los mínimos legales.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (ProbationMonths is < MinProbationMonths or > MaxProbationMonths)
            errors.Add("El período de prueba debe ser de 6 a 12 meses (art. 92 bis).");
        void Min(int? value, int legal, string label)
        {
            if (value is int v && v < legal)
                errors.Add($"{label}: el convenio no puede otorgar menos que la ley ({legal}).");
        }
        Min(BirthDays, 2, "Nacimiento de hijo");
        Min(MarriageDays, 10, "Matrimonio");
        Min(BereavementCloseDays, 3, "Fallecimiento de cónyuge, hijo o padre");
        Min(BereavementSiblingDays, 1, "Fallecimiento de hermano");
        Min(StudyDaysPerExam, 2, "Examen (por examen)");
        Min(StudyDaysPerYear, ArgentinaLct.StudyDaysPerYear, "Examen (por año)");
        if (ExtraVacationDays < 0) errors.Add("Los días adicionales de vacaciones no pueden ser negativos.");
        if (SeveranceCap is <= 0) errors.Add("El tope de indemnización debe ser mayor a cero.");
        return errors;
    }

    /// <summary>Requisito legal de un período de prueba extendido, o null si es el de ley.</summary>
    public static string? ProbationNote(int months) => months switch
    {
        <= MinProbationMonths => null,
        <= 8 => "Hasta 8 meses: empresas de 6 a 100 trabajadores, si lo prevé el convenio (art. 92 bis).",
        _    => "Más de 8 meses (hasta 12): solo empresas de hasta 5 trabajadores, si lo prevé el convenio (art. 92 bis)."
    };
}

/// <summary>Convenio aplicable al tenant (una fila por tenant).</summary>
public sealed class TenantLaborSettings : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public string? ConventionName { get; set; }
    public int ProbationMonths { get; set; } = ConventionTerms.MinProbationMonths;
    public int? BirthDays { get; set; }
    public int? MarriageDays { get; set; }
    public int? BereavementCloseDays { get; set; }
    public int? BereavementSiblingDays { get; set; }
    public int? StudyDaysPerExam { get; set; }
    public int? StudyDaysPerYear { get; set; }
    public int ExtraVacationDays { get; set; }
    public decimal? SeveranceCap { get; set; }

    public ConventionTerms ToTerms() => new()
    {
        Name = ConventionName, ProbationMonths = ProbationMonths, BirthDays = BirthDays, MarriageDays = MarriageDays,
        BereavementCloseDays = BereavementCloseDays, BereavementSiblingDays = BereavementSiblingDays,
        StudyDaysPerExam = StudyDaysPerExam, StudyDaysPerYear = StudyDaysPerYear,
        ExtraVacationDays = ExtraVacationDays, SeveranceCap = SeveranceCap
    };
}
