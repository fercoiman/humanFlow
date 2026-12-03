using System.Globalization;
using HumanFlow.Domain.Auditing;
using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Security;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using HumanFlow.Web.Data.Auditing;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Auditing;

/// <summary>
/// Cada guardado deja rastro de quién cambió qué y con qué valores, sin que las pantallas lo pidan.
/// </summary>
public sealed class AuditInterceptorTests
{
    private sealed record Ctx(ApplicationDbContext Db, Guid Tenant, ApplicationUser User);

    private static async Task<Ctx> Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        var tenant = new Tenant { Name = "T", Slug = "t", CountryCode = "AR" };
        db.Tenants.Add(tenant);
        var user = new ApplicationUser { UserName = "ana@demo.test", Email = "ana@demo.test", TenantId = tenant.Id };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return new Ctx(db, tenant.Id, user);
    }

    private static Employee NewEmployee(Guid tenant) => new()
    {
        TenantId = tenant, EmployeeNumber = "EMP-1", FirstName = "Ana", LastName = "Paz", HireDate = new DateOnly(2024, 1, 15)
    };

    private static List<AuditEntry> Entries(ApplicationDbContext db, string type)
        => db.AuditEntries.IgnoreQueryFilters().Where(a => a.EntityType == type).OrderBy(a => a.OccurredAt).ToList();

    [Fact]
    public async Task creating_an_employee_records_created_with_values_and_actor()
    {
        var c = await Setup();
        c.Db.SetActor(c.User.Id);
        var e = NewEmployee(c.Tenant);
        c.Db.Employees.Add(e);
        await c.Db.SaveChangesAsync();

        var entry = Assert.Single(Entries(c.Db, nameof(Employee)));
        Assert.Equal(AuditAction.Created, entry.Action);
        Assert.Equal(c.User.Id, entry.UserId);
        Assert.Equal("ana@demo.test", entry.UserName);
        Assert.Equal(c.Tenant, entry.TenantId);
        Assert.Equal(e.Id, entry.EmployeeId);
        Assert.Equal(e.Id.ToString(), entry.EntityId);
        Assert.Equal("EMP-1 Ana Paz", entry.Summary);
        Assert.Contains(new AuditChange("FirstName", null, "Ana"), AuditChange.Parse(entry.Changes));
        Assert.Equal(c.User.Id, e.CreatedByUserId);
    }

    [Fact]
    public async Task updating_records_only_changed_fields()
    {
        var c = await Setup();
        c.Db.SetActor(c.User.Id);
        var e = NewEmployee(c.Tenant);
        c.Db.Employees.Add(e);
        await c.Db.SaveChangesAsync();

        e.LastName = "Pérez";
        await c.Db.SaveChangesAsync();

        var updated = Assert.Single(Entries(c.Db, nameof(Employee)), a => a.Action == AuditAction.Updated);
        Assert.Equal([new AuditChange("LastName", "Paz", "Pérez")], AuditChange.Parse(updated.Changes));
        Assert.Equal(c.User.Id, e.UpdatedByUserId);
        Assert.NotNull(e.UpdatedAt);
    }

    [Fact]
    public async Task soft_delete_and_restore_are_recorded()
    {
        var c = await Setup();
        var e = NewEmployee(c.Tenant);
        c.Db.Employees.Add(e);
        await c.Db.SaveChangesAsync();

        e.IsDeleted = true;
        await c.Db.SaveChangesAsync();
        e.IsDeleted = false;
        await c.Db.SaveChangesAsync();

        var actions = Entries(c.Db, nameof(Employee)).Select(a => a.Action).ToList();
        Assert.Equal([AuditAction.Created, AuditAction.Deleted, AuditAction.Restored], actions);
    }

    [Fact]
    public async Task only_ignored_fields_changed_records_nothing()
    {
        var c = await Setup();
        var e = NewEmployee(c.Tenant);
        c.Db.Employees.Add(e);
        await c.Db.SaveChangesAsync();
        var before = c.Db.AuditEntries.IgnoreQueryFilters().Count();

        e.UpdatedAt = DateTimeOffset.UtcNow.AddDays(-1);
        c.User.AccessFailedCount = 3;
        await c.Db.SaveChangesAsync();

        Assert.Equal(before, c.Db.AuditEntries.IgnoreQueryFilters().Count());
    }

    [Fact]
    public async Task password_hash_is_masked()
    {
        var c = await Setup();
        c.User.PasswordHash = "AQAAAAIAAYagAAAAEanterior";
        await c.Db.SaveChangesAsync();

        c.User.PasswordHash = "AQAAAAIAAYagAAAAEsecreto"; // cambio de contraseña
        await c.Db.SaveChangesAsync();

        var entry = Entries(c.Db, nameof(ApplicationUser)).Last(a => a.Action == AuditAction.Updated);
        Assert.Contains(new AuditChange("PasswordHash", AuditFields.SecretValue, AuditFields.SecretValue), AuditChange.Parse(entry.Changes));
        Assert.DoesNotContain("secreto", entry.Changes);
    }

    [Fact]
    public async Task values_are_culture_invariant()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("es-AR");
        try
        {
            var c = await Setup();
            var e = NewEmployee(c.Tenant);
            c.Db.Employees.Add(e);
            c.Db.SalaryHistories.Add(new SalaryHistory
            {
                TenantId = c.Tenant, EmployeeId = e.Id, EffectiveDate = new DateOnly(2026, 12, 3), GrossAmount = 850000.50m
            });
            await c.Db.SaveChangesAsync();

            var changes = AuditChange.Parse(Assert.Single(Entries(c.Db, nameof(SalaryHistory))).Changes);
            Assert.Equal("850000.50", changes.Single(x => x.Field == "GrossAmount").New);
            Assert.Equal("2026-12-03", changes.Single(x => x.Field == "EffectiveDate").New);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task without_actor_the_system_is_recorded()
    {
        var c = await Setup();
        c.Db.Employees.Add(NewEmployee(c.Tenant));
        await c.Db.SaveChangesAsync();

        var entry = Assert.Single(Entries(c.Db, nameof(Employee)));
        Assert.Null(entry.UserId);
        Assert.Equal(AuditEntry.SystemUserName, entry.UserName);
    }

    [Fact]
    public async Task admin_bypass_records_the_entity_tenant()
    {
        var c = await Setup();
        var other = new Tenant { Name = "B", Slug = "b", CountryCode = "UY" };
        c.Db.Tenants.Add(other);
        await c.Db.SaveChangesAsync();

        c.Db.SetActor(c.User.Id); // administrador global del tenant T trabajando con bypass
        c.Db.Employees.Add(NewEmployee(other.Id));
        await c.Db.SaveChangesAsync();

        Assert.Equal(other.Id, Assert.Single(Entries(c.Db, nameof(Employee))).TenantId);
        Assert.Equal(other.Id, Entries(c.Db, nameof(Tenant)).Single(a => a.EntityId == other.Id.ToString()).TenantId);
    }

    [Fact]
    public async Task role_links_take_the_tenant_of_their_role_and_a_readable_summary()
    {
        // Administrador global del tenant T editando roles del tenant B (con bypass)
        var c = await Setup();
        var other = new Tenant { Name = "B", Slug = "b", CountryCode = "UY" };
        var role = new Role { TenantId = other.Id, Name = "Analista", Description = "x" };
        c.Db.Tenants.Add(other);
        c.Db.HumanFlowRoles.Add(role);
        await c.Db.SaveChangesAsync();
        c.Db.SetTenant(c.Tenant);
        c.Db.DisableTenantFilter();
        c.Db.SetActor(c.User.Id);

        c.Db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionKey = Permissions.CompensationManage });
        c.Db.UserTenantRoles.Add(new UserTenantRole { UserId = c.User.Id, RoleId = role.Id });
        await c.Db.SaveChangesAsync();

        var permission = Assert.Single(Entries(c.Db, nameof(RolePermission)));
        Assert.Equal(other.Id, permission.TenantId);
        Assert.Equal("Analista — Gestionar compensaciones", permission.Summary);
        var link = Assert.Single(Entries(c.Db, nameof(UserTenantRole)));
        Assert.Equal(other.Id, link.TenantId);
        Assert.Equal("ana@demo.test — Analista", link.Summary);
    }

    [Fact]
    public async Task operator_name_is_kept_after_rename()
    {
        var c = await Setup();
        c.Db.SetActor(c.User.Id);
        c.Db.Employees.Add(NewEmployee(c.Tenant));
        await c.Db.SaveChangesAsync();

        c.User.Email = "ana.paz@demo.test";
        c.User.UserName = "ana.paz@demo.test";
        await c.Db.SaveChangesAsync();

        Assert.Equal("ana@demo.test", Assert.Single(Entries(c.Db, nameof(Employee))).UserName);
    }

    [Fact]
    public async Task excluded_entities_are_not_audited()
    {
        var c = await Setup();
        var e = NewEmployee(c.Tenant);
        c.Db.Employees.Add(e);
        c.Db.EmployeeEvents.Add(new EmployeeEvent { TenantId = c.Tenant, EmployeeId = e.Id, EventType = "x", Title = "x" });
        await c.Db.SaveChangesAsync();

        Assert.Empty(Entries(c.Db, nameof(EmployeeEvent)));
    }

    [Fact]
    public async Task audit_entries_cannot_be_modified_through_ef()
    {
        var c = await Setup();
        c.Db.Employees.Add(NewEmployee(c.Tenant));
        await c.Db.SaveChangesAsync();

        var entry = Entries(c.Db, nameof(Employee)).Single();
        entry.UserName = "otro";

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => c.Db.SaveChangesAsync());
        Assert.Equal("La auditoría no se puede modificar ni borrar.", error.Message);
    }
}
