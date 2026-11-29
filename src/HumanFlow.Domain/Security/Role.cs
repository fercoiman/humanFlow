using HumanFlow.Domain.Common;

namespace HumanFlow.Domain.Security;

public sealed class Role : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public bool IsSystemRole { get; set; }

    /// <summary>Identificador estable de roles de sistema (ver <see cref="SystemRoleKeys"/>); null en roles creados por el usuario.</summary>
    public string? SystemKey { get; set; }
}

public static class SystemRoleKeys
{
    /// <summary>Administrador del tenant: gestiona usuarios y roles de su tenant.</summary>
    public const string TenantAdmin = "tenant-admin";
}
