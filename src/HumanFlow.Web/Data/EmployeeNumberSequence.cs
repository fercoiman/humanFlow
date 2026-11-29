namespace HumanFlow.Web.Data;

/// <summary>Último número de legajo asignado en el tenant. Solo avanza: un número nunca se reutiliza.</summary>
public sealed class EmployeeNumberSequence
{
    public Guid TenantId { get; set; }
    public int LastNumber { get; set; }
}
