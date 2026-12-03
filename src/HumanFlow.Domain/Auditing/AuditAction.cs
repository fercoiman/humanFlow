namespace HumanFlow.Domain.Auditing;

/// <summary>Qué hizo el operador con el registro.</summary>
public enum AuditAction
{
    Created,
    Updated,
    /// <summary>Baja lógica (IsDeleted pasó a true).</summary>
    Deleted,
    /// <summary>Reactivación (IsDeleted volvió a false).</summary>
    Restored,
    /// <summary>Exportación de la auditoría.</summary>
    Exported
}
