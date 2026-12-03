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
    Other       = 9,
    Adoption    = 10,
    BloodDonation = 11,
    MedicalExam = 12,
    DisabilityCare = 13
}

/// <summary>Parentesco en la licencia por fallecimiento (LCT art. 158 c y d).</summary>
public enum BereavementRelation
{
    SpouseOrPartner = 1,
    Child           = 2,
    Parent          = 3,
    Sibling         = 4,
    Other           = 9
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

    // Datos para controlar la licencia contra la legislación del país del tenant
    public BereavementRelation? Relation { get; set; }
    public DateOnly? ExpectedBirthDate { get; set; }
    /// <summary>Período vacacional al que se imputan las vacaciones; null = el de la fecha de inicio.</summary>
    public int? VacationYear { get; set; }
    /// <summary>Motivo por el que se registró a pesar de las advertencias legales, y cuáles eran.</summary>
    public string? ComplianceNote { get; set; }
}
