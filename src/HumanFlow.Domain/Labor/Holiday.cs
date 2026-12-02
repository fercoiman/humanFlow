using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Labor;

public enum HolidayKind
{
    /// <summary>Feriado nacional: no se trabaja (o se paga como feriado).</summary>
    National       = 1,
    /// <summary>Día no laborable (incluye los puentes turísticos): optativo para el empleador privado.</summary>
    NonWorkingDay  = 2,
    /// <summary>Feriado provincial o municipal.</summary>
    Local          = 3,
    /// <summary>Día no trabajado que otorga la empresa o el convenio.</summary>
    Company        = 4
}

/// <summary>Día del calendario laboral del tenant. Solo los que tienen <see cref="IsDayOff"/> cuentan como no hábiles.</summary>
public sealed class Holiday : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public DateOnly Date { get; set; }
    /// <summary>País del feriado (ISO alfa-2).</summary>
    public string CountryCode { get; set; } = "AR";
    /// <summary>Provincia/estado: null = todo el país.</summary>
    public string? StateName { get; set; }
    public required string Name { get; set; }
    public HolidayKind Kind { get; set; } = HolidayKind.National;
    /// <summary>La empresa no trabaja ese día: se descuenta de los días hábiles.</summary>
    public bool IsDayOff { get; set; } = true;
}
