using HumanFlow.Domain.Security;
using HumanFlow.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Security;

public static class UserAccess
{
    /// <summary>Usuarios (activos, no archivados) que tienen el rol de administrador de su tenant.</summary>
    public static IQueryable<string> TenantAdminUserIds(ApplicationDbContext db)
        => from ur in db.UserTenantRoles
           join r in db.HumanFlowRoles on ur.RoleId equals r.Id
           join u in db.Users on ur.UserId equals u.Id
           where r.SystemKey == SystemRoleKeys.TenantAdmin && !r.IsDeleted
              && r.TenantId == u.TenantId && !u.IsArchived
           select u.Id;

    /// <summary>Datos de autorización del usuario, leídos siempre de la base. Null si no existe o está archivado.</summary>
    public static async Task<UserActor?> GetActorAsync(ApplicationDbContext db, string userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && !u.IsArchived)
            .Select(u => new { u.Id, u.TenantId, u.PlatformRole })
            .FirstOrDefaultAsync(ct);
        if (user is null) return null;

        var isTenantAdmin = await TenantAdminUserIds(db).AnyAsync(id => id == userId, ct);
        return new UserActor(user.Id, user.TenantId,
            IsGlobalAdmin: user.PlatformRole == PlatformRole.PlatformAdministrator,
            IsTenantAdmin: isTenantAdmin);
    }
}
