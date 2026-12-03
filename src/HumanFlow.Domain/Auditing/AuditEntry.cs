using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Auditing;

/// <summary>
/// Cambio registrado para el auditor externo: quién, cuándo, qué registro y qué valores.
/// Inmutable: la base rechaza UPDATE y DELETE (disparador TR_AuditEntries_Immutable).
/// </summary>
public sealed class AuditEntry : Entity, ITenantScoped
{
    public const string SystemUserName = "Sistema";

    public Guid TenantId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    /// <summary>Operador; null = proceso del sistema.</summary>
    public string? UserId { get; set; }

    /// <summary>Email o nombre del operador tal como era al momento del cambio.</summary>
    public string UserName { get; set; } = SystemUserName;

    public AuditAction Action { get; set; }
    public required string EntityType { get; set; }
    public required string EntityId { get; set; }

    /// <summary>Legajo relacionado, para filtrar todo lo que se hizo sobre un empleado.</summary>
    public Guid? EmployeeId { get; set; }

    /// <summary>Texto corto que identifica el registro (p. ej. "EMP-0012 Ana Paz").</summary>
    public string? Summary { get; set; }

    /// <summary>JSON: lista de { field, old, new }.</summary>
    public string Changes { get; set; } = "[]";
}
