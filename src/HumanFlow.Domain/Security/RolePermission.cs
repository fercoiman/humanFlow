namespace HumanFlow.Domain.Security;

/// <summary>Permiso otorgado a un rol del tenant (ver <see cref="Permissions"/>).</summary>
public sealed class RolePermission
{
    public Guid RoleId { get; set; }
    public required string PermissionKey { get; set; }
}
