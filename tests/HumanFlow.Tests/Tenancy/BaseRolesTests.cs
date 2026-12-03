using HumanFlow.Domain.Security;
using HumanFlow.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Tenancy;

/// <summary>
/// La auditoría la ve el auditor externo y la administración, nunca el operador de RRHH auditado.
/// </summary>
public sealed class BaseRolesTests
{
    private static ApplicationDbContext NewDb()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        return db;
    }

    private static bool Grants(ApplicationDbContext db, string roleName, string permission)
        => db.RolePermissions.Any(rp => rp.PermissionKey == permission
                                        && db.HumanFlowRoles.Any(r => r.Id == rp.RoleId && r.Name == roleName));

    [Fact]
    public async Task base_roles_auditor_reads_audit_and_analyst_does_not()
    {
        await using var db = NewDb();
        await TenantSetup.CreateBaseRolesAsync(db, Guid.NewGuid());

        Assert.True(Grants(db, TenantSetup.AuditorRoleName, Permissions.AuditRead));
        Assert.True(Grants(db, TenantSetup.AdminRoleName, Permissions.AuditRead));
        Assert.False(Grants(db, TenantSetup.AnalystRoleName, Permissions.AuditRead));
    }

    [Fact]
    public async Task existing_auditor_roles_get_audit_read_once()
    {
        await using var db = NewDb();
        var tenant = Guid.NewGuid();
        var auditor = new Role { TenantId = tenant, Name = TenantSetup.AuditorRoleName, Description = "Auditor", IsSystemRole = true };
        var custom  = new Role { TenantId = tenant, Name = "Consulta", Description = "Consulta", IsSystemRole = false };
        db.HumanFlowRoles.AddRange(auditor, custom);
        await db.SaveChangesAsync();

        await TenantSetup.EnsureAuditorCanReadAuditAsync(db);
        await TenantSetup.EnsureAuditorCanReadAuditAsync(db);

        Assert.Equal(1, db.RolePermissions.Count(rp => rp.RoleId == auditor.Id && rp.PermissionKey == Permissions.AuditRead));
        Assert.False(db.RolePermissions.Any(rp => rp.RoleId == custom.Id));
    }

    [Fact]
    public void audit_read_is_a_read_permission_admins_have()
    {
        var info = Assert.Single(Permissions.All, p => p.Key == Permissions.AuditRead);
        Assert.False(info.IsManage);
        Assert.Equal("Auditoría", info.Module);
        Assert.True(Permissions.Has(new UserActor("t", Guid.NewGuid(), IsGlobalAdmin: false, IsTenantAdmin: true), new HashSet<string>(), Permissions.AuditRead));
    }

    [Fact]
    public async Task base_roles_analyst_and_auditor_read_reports()
    {
        await using var db = NewDb();
        await TenantSetup.CreateBaseRolesAsync(db, Guid.NewGuid());

        Assert.True(Grants(db, TenantSetup.AdminRoleName, Permissions.ReportsRead));
        Assert.True(Grants(db, TenantSetup.AnalystRoleName, Permissions.ReportsRead));
        Assert.True(Grants(db, TenantSetup.AuditorRoleName, Permissions.ReportsRead));
        Assert.False(Assert.Single(Permissions.All, p => p.Key == Permissions.ReportsRead).IsManage);
    }

    [Fact]
    public async Task existing_system_roles_get_reports_read_once()
    {
        await using var db = NewDb();
        var tenant = Guid.NewGuid();
        var analyst = new Role { TenantId = tenant, Name = TenantSetup.AnalystRoleName, Description = "Analista", IsSystemRole = true };
        var auditor = new Role { TenantId = tenant, Name = TenantSetup.AuditorRoleName, Description = "Auditor", IsSystemRole = true };
        var custom  = new Role { TenantId = tenant, Name = "Consulta", Description = "Consulta", IsSystemRole = false };
        db.HumanFlowRoles.AddRange(analyst, auditor, custom);
        await db.SaveChangesAsync();

        await TenantSetup.EnsureSystemRolesCanReadReportsAsync(db);
        await TenantSetup.EnsureSystemRolesCanReadReportsAsync(db);

        Assert.Equal(1, db.RolePermissions.Count(rp => rp.RoleId == analyst.Id && rp.PermissionKey == Permissions.ReportsRead));
        Assert.Equal(1, db.RolePermissions.Count(rp => rp.RoleId == auditor.Id && rp.PermissionKey == Permissions.ReportsRead));
        Assert.False(db.RolePermissions.Any(rp => rp.RoleId == custom.Id));
    }
}
