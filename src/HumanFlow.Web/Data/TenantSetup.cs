using HumanFlow.Domain.Security;

namespace HumanFlow.Web.Data;

/// <summary>Configuración inicial de un tenant: roles base con sus permisos por defecto.</summary>
public static class TenantSetup
{
    public const string AdminRoleName   = "Administrador RRHH";
    public const string AnalystRoleName = "Analista RRHH";
    public const string AuditorRoleName = "Auditor";

    /// <summary>Crea los roles base del tenant (Administrador RRHH es el admin del tenant) y les asigna permisos.</summary>
    public static async Task<Role> CreateBaseRolesAsync(ApplicationDbContext db, Guid tenantId)
    {
        var admin   = new Role { TenantId = tenantId, Name = AdminRoleName,   Description = "Gestiona usuarios, roles, legajos, contactos y datos maestros del tenant.", IsSystemRole = true, SystemKey = SystemRoleKeys.TenantAdmin };
        var analyst = new Role { TenantId = tenantId, Name = AnalystRoleName, Description = "Opera el legajo y mantiene datos de empleados y contactos.", IsSystemRole = true };
        var auditor = new Role { TenantId = tenantId, Name = AuditorRoleName, Description = "Consulta información sin editarla.", IsSystemRole = true };
        db.HumanFlowRoles.AddRange(admin, analyst, auditor);
        await db.SaveChangesAsync();

        void Grant(Role role, IEnumerable<string> keys)
            => db.RolePermissions.AddRange(keys.Select(k => new RolePermission { RoleId = role.Id, PermissionKey = k }));
        Grant(admin,   Permissions.All.Select(p => p.Key));
        Grant(analyst, Permissions.All.Where(p => !p.Key.StartsWith("compensation.")).Select(p => p.Key));
        Grant(auditor, Permissions.All.Where(p => !p.IsManage).Select(p => p.Key));
        await db.SaveChangesAsync();
        return admin;
    }
}
