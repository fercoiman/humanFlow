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
}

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
            .Where(r => r is UsersAdminRequirement or GlobalAdminRequirement)
            .ToList();
        if (pending.Count == 0) return;

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return;

        await using var scope = scopeFactory.CreateAsyncScope();
        var db    = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var actor = await UserAccess.GetActorAsync(db, userId);
        if (actor is null) return;

        foreach (var requirement in pending)
        {
            var ok = requirement switch
            {
                UsersAdminRequirement  => UserManagementPolicy.CanAccessUsersAdmin(actor),
                GlobalAdminRequirement => actor.IsGlobalAdmin,
                _                      => false
            };
            if (ok) context.Succeed(requirement);
        }
    }
}
