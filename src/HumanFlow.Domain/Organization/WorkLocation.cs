using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Organization;

/// <summary>Sede de la empresa. Las inactivas no se ofrecen para nuevas asignaciones pero siguen valiendo en el historial.</summary>
public sealed class WorkLocation : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public string? Code { get; set; }
    /// <summary>País (ISO alfa-2).</summary>
    public required string CountryCode { get; set; }
    /// <summary>Provincia/estado/isla.</summary>
    public string? StateName { get; set; }
    public Guid? CityId { get; set; }
    public string? AddressStreet { get; set; }
    public bool IsActive { get; set; } = true;
}
