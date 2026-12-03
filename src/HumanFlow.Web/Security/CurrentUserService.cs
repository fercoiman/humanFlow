using System.Security.Claims;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Data;
using Microsoft.AspNetCore.Components.Authorization;

namespace HumanFlow.Web.Security;

/// <summary>
/// Usuario actual y su tenant. Se consulta la base en cada llamada para que los cambios
/// de roles o el archivado se apliquen sin esperar a un nuevo inicio de sesión.
/// </summary>
public sealed class CurrentUserService(AuthenticationStateProvider authStateProvider, ApplicationDbContext db)
{
    public async Task<UserActor?> GetAsync()
    {
        var state  = await authStateProvider.GetAuthenticationStateAsync();
        var userId = state.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return null;
        var actor = await UserAccess.GetActorAsync(db, userId);
        if (actor is not null)
        {
            db.SetTenant(actor.TenantId);
            db.SetActor(userId);
        }
        return actor;
    }

    /// <summary>Usuario actual con sus permisos, leídos de la base en cada llamada.</summary>
    public async Task<UserAccessInfo?> GetAccessAsync()
    {
        var state  = await authStateProvider.GetAuthenticationStateAsync();
        var userId = state.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return null;
        var access = await UserAccess.GetAccessAsync(db, userId);
        if (access is not null)
        {
            db.SetTenant(access.Actor.TenantId);
            db.SetActor(userId);
        }
        return access;
    }

    /// <summary>Verificación del lado del servidor antes de cada acción.</summary>
    public async Task<bool> CanAsync(string permission)
        => (await GetAccessAsync())?.Can(permission) ?? false;

    /// <summary>Tenant del usuario actual. Las páginas que lo usan requieren [Authorize].</summary>
    public async Task<Guid> GetTenantIdAsync()
        => (await GetAsync())?.TenantId
           ?? throw new InvalidOperationException("No hay un usuario autenticado y activo.");
}
