using System.Security.Claims;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Data;
using Microsoft.AspNetCore.Authorization;

namespace HumanFlow.Web.Security;

public static class Policies
{
    /// <summary>Administrador global o administrador del tenant.</summary>
    public const string UsersAdmin = "UsersAdmin";

    /// <summary>Solo administradores globales.</summary>
    public const string GlobalAdmin = "GlobalAdmin";

    // Un policy por permiso del catálogo (ver Permissions): "perm:" + clave
    public const string EmployeesRead    = "perm:" + Permissions.EmployeesRead;
    public const string ContactsRead     = "perm:" + Permissions.ContactsRead;
    public const string RecruitmentRead  = "perm:" + Permissions.RecruitmentRead;
    public const string MasterDataRead   = "perm:" + Permissions.MasterDataRead;
    public const string AuditRead        = "perm:" + Permissions.AuditRead;
    public const string ReportsRead      = "perm:" + Permissions.ReportsRead;

    public static string For(string permission) => "perm:" + permission;
}

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class UsersAdminRequirement : IAuthorizationRequirement;
public sealed class GlobalAdminRequirement : IAuthorizationRequirement;

/// <summary>
/// Evalúa los requisitos de administración contra la base (no contra claims), así un rol
/// quitado o un usuario archivado pierde el acceso de inmediato. Usa un scope propio para
/// no compartir el DbContext del circuito con la página.
/// </summary>
public sealed class AdminRequirementHandler(IServiceScopeFactory scopeFactory) : IAuthorizationHandler
{
    public async Task HandleAsync(AuthorizationHandlerContext context)
    {
        var pending = context.PendingRequirements
            .Where(r => r is UsersAdminRequirement or GlobalAdminRequirement or PermissionRequirement)
            .ToList();
        if (pending.Count == 0) return;

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return;

        await using var scope = scopeFactory.CreateAsyncScope();
        var db    = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var access = await UserAccess.GetAccessAsync(db, userId);
        if (access is null) return;
        var actor = access.Actor;

        foreach (var requirement in pending)
        {
            var ok = requirement switch
            {
                UsersAdminRequirement    => UserManagementPolicy.CanAccessUsersAdmin(actor),
                GlobalAdminRequirement   => actor.IsGlobalAdmin,
                PermissionRequirement pr => access.Can(pr.Permission),
                _                        => false
            };
            if (ok) context.Succeed(requirement);
        }
    }
}
