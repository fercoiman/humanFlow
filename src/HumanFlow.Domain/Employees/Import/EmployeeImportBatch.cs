using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Employees.Import;

/// <summary>Registro de una importación de legajos: quién, cuándo, de qué archivo y con qué resultado.</summary>
public sealed class EmployeeImportBatch : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public required string FileName { get; set; }
    public string? ImportedBy { get; set; }
    public int TotalRows { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public int JobPositionsCreated { get; set; }
    public int OrganizationUnitsCreated { get; set; }
}
