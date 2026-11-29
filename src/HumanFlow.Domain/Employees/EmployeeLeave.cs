using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Employees;

public enum LeaveType
{
    Vacation    = 1,
    Sickness    = 2,
    Maternity   = 3,
    Paternity   = 4,
    Study       = 5,
    Marriage    = 6,
    Bereavement = 7,
    Unpaid      = 8,
    Other       = 9
}

/// <summary>Licencia del empleado. Mientras <see cref="ReturnDate"/> es null, el empleado está de licencia.</summary>
public sealed class EmployeeLeave : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public LeaveType Type { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? ExpectedReturnDate { get; set; }
    /// <summary>Fecha de reincorporación (primer día de vuelta al trabajo).</summary>
    public DateOnly? ReturnDate { get; set; }
    public string? Notes { get; set; }
}
