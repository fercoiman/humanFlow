namespace HumanFlow.Web.Data;

/// <summary>Asignación de un rol del tenant (HumanFlowRoles) a un usuario.</summary>
public sealed class UserTenantRole
{
    public required string UserId { get; set; }
    public Guid RoleId { get; set; }
}
