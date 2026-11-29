using HumanFlow.Domain.Security;

namespace HumanFlow.Web.Security;

/// <summary>Usuario actual y los permisos otorgados por sus roles.</summary>
public sealed record UserAccessInfo(UserActor Actor, IReadOnlySet<string> Granted)
{
    public bool Can(string permission) => Permissions.Has(Actor, Granted, permission);
}
