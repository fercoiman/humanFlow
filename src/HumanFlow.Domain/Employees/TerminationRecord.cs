using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Employees;

public sealed class TerminationRecord : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateOnly ExitDate { get; set; }
    public ExitType ExitType { get; set; }
    public string? Reason { get; set; }
    public string? ExitInterviewNotes { get; set; }
    public bool IsEligibleForRehire { get; set; } = true;
    /// <summary>Fecha en que se notificó el preaviso o la renuncia.</summary>
    public DateOnly? NoticeDate { get; set; }
    /// <summary>Motivo por el que se registró a pesar de las advertencias legales, y cuáles eran.</summary>
    public string? ComplianceNote { get; set; }
    /// <summary>Liquidación final estimada al registrar la baja (ARS) y su detalle por concepto.</summary>
    public decimal? SeveranceTotalArs { get; set; }
    public string? SeveranceDetail { get; set; }
}
