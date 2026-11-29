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

    /// <summary>Permisos otorgados al usuario por sus roles (solo roles vigentes de su tenant).</summary>
    public static async Task<HashSet<string>> GetGrantedPermissionsAsync(ApplicationDbContext db, string userId, CancellationToken ct = default)
    {
        var keys = await (from ur in db.UserTenantRoles
                          join r in db.HumanFlowRoles on ur.RoleId equals r.Id
                          join u in db.Users on ur.UserId equals u.Id
                          join rp in db.RolePermissions on r.Id equals rp.RoleId
                          where ur.UserId == userId && !r.IsDeleted && r.TenantId == u.TenantId && !u.IsArchived
                          select rp.PermissionKey)
                         .Distinct()
                         .ToListAsync(ct);
        return keys.ToHashSet();
    }

    public static async Task<UserAccessInfo?> GetAccessAsync(ApplicationDbContext db, string userId, CancellationToken ct = default)
    {
        var actor = await GetActorAsync(db, userId, ct);
        return actor is null ? null : new UserAccessInfo(actor, await GetGrantedPermissionsAsync(db, userId, ct));
    }

    /// <summary>Datos de autorización del usuario, leídos siempre de la base. Null si no existe o está archivado.</summary>
    public static async Task<UserActor?> GetActorAsync(ApplicationDbContext db, string userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && !u.IsArchived)
            .Select(u => new { u.Id, u.TenantId, u.PlatformRole, u.WorkingTenantId })
            .FirstOrDefaultAsync(ct);
        if (user is null) return null;

        var isGlobalAdmin = user.PlatformRole == PlatformRole.PlatformAdministrator;
        var isTenantAdmin = await TenantAdminUserIds(db).AnyAsync(id => id == userId, ct);

        // El admin global trabaja sobre el tenant elegido (si sigue existiendo); el resto, sobre el propio
        var tenantId = user.TenantId;
        if (isGlobalAdmin && user.WorkingTenantId is Guid working
            && await db.Tenants.AnyAsync(t => t.Id == working && !t.IsDeleted, ct))
            tenantId = working;

        return new UserActor(user.Id, tenantId,
            IsGlobalAdmin: user.PlatformRole == PlatformRole.PlatformAdministrator,
            IsTenantAdmin: isTenantAdmin);
    }
}
