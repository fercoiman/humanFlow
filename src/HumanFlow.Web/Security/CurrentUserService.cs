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
        return userId is null ? null : await UserAccess.GetActorAsync(db, userId);
    }

    /// <summary>Tenant del usuario actual. Las páginas que lo usan requieren [Authorize].</summary>
    public async Task<Guid> GetTenantIdAsync()
        => (await GetAsync())?.TenantId
           ?? throw new InvalidOperationException("No hay un usuario autenticado y activo.");
}
