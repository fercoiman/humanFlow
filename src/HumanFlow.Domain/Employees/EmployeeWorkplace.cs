using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Employees;

public enum WorkMode
{
    OnSite = 1,
    Remote = 2
}

/// <summary>De dónde toma los feriados un empleado remoto.</summary>
public enum HolidaySource
{
    /// <summary>De su propio país/provincia.</summary>
    Own = 1,
    /// <summary>De una sede de la empresa.</summary>
    Location = 2
}

/// <summary>Período en que un lugar de trabajo rige al empleado. <see cref="EndDate"/> es inclusivo, como en <see cref="PositionHistory"/>.</summary>
public sealed class EmployeeWorkplace : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public WorkMode Mode { get; set; } = WorkMode.OnSite;
    /// <summary>Sede (modalidad <see cref="WorkMode.OnSite"/>).</summary>
    public Guid? WorkLocationId { get; set; }
    /// <summary>País del remoto (ISO alfa-2).</summary>
    public string? CountryCode { get; set; }
    public string? StateName { get; set; }
    public Guid? CityId { get; set; }
    public HolidaySource HolidaySource { get; set; } = HolidaySource.Own;
    /// <summary>Sede de la que el remoto toma los feriados (<see cref="HolidaySource.Location"/>).</summary>
    public Guid? HolidayLocationId { get; set; }
    public string? Notes { get; set; }
    public string? OverrideReason { get; set; }
}
