using ClosedXML.Excel;
using HumanFlow.Domain.Auditing;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using HumanFlow.Web.Data.Auditing;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Auditing;

/// <summary>Lo que ve y exporta el auditor: filtrado, más reciente primero y en español.</summary>
public sealed class AuditQueryTests
{
    private static readonly Guid E1 = Guid.NewGuid();
    private static readonly Guid E2 = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, Guid Tenant);

    private static async Task<Ctx> Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        var tenant = new Tenant { Name = "T", Slug = "t", CountryCode = "AR" };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        return new Ctx(db, tenant.Id);
    }

    private static AuditEntry Entry(Guid tenant, DateTimeOffset at, Guid? employee, params AuditChange[] changes) => new()
    {
        TenantId = tenant, OccurredAt = at, UserName = "ana@demo.test", Action = AuditAction.Updated,
        EntityType = "Employee", EntityId = (employee ?? Guid.Empty).ToString(), EmployeeId = employee,
        Summary = "EMP-1 Ana Paz", Changes = AuditChange.Serialize(changes)
    };

    private static DateTimeOffset At(int month, int day, int hour = 15) => new(2026, month, day, hour, 0, 0, TimeSpan.Zero);

    private static AuditFilter Filter(Guid? employee = null, int fromMonth = 1, int fromDay = 1, int toMonth = 12, int toDay = 31)
        => new(new DateOnly(2026, fromMonth, fromDay), new DateOnly(2026, toMonth, toDay), null, employee, "Employee", null);

    [Fact]
    public async Task search_filters_by_employee_and_period()
    {
        var c = await Setup();
        c.Db.AuditEntries.AddRange(
            Entry(c.Tenant, At(11, 10), E1),
            Entry(c.Tenant, At(12, 1, 23), E1),
            Entry(c.Tenant, At(12, 1), E2),
            Entry(Guid.NewGuid(), At(12, 1), E1)); // otro tenant
        await c.Db.SaveChangesAsync();

        var (rows, total) = await AuditQuery.SearchAsync(c.Db, c.Tenant, Filter(E1, 11, 15, 12, 1), page: 1, pageSize: 50);

        Assert.Equal(1, total);
        Assert.Equal(At(12, 1, 23), Assert.Single(rows).OccurredAt);
    }

    [Fact]
    public async Task search_is_newest_first_and_paged()
    {
        var c = await Setup();
        c.Db.AuditEntries.AddRange(Entry(c.Tenant, At(12, 1), E1), Entry(c.Tenant, At(12, 3), E1), Entry(c.Tenant, At(12, 2), E1));
        await c.Db.SaveChangesAsync();

        var (first, total) = await AuditQuery.SearchAsync(c.Db, c.Tenant, Filter(E1), page: 1, pageSize: 2);
        var (second, _) = await AuditQuery.SearchAsync(c.Db, c.Tenant, Filter(E1), page: 2, pageSize: 2);

        Assert.Equal(3, total);
        Assert.Equal([At(12, 3), At(12, 2)], first.Select(r => r.OccurredAt));
        Assert.Equal(At(12, 1), Assert.Single(second).OccurredAt);
    }

    [Fact]
    public async Task changes_are_rendered_in_spanish_with_names()
    {
        var c = await Setup();
        var analyst = new JobPosition { TenantId = c.Tenant, Title = "Analista" };
        var lead = new JobPosition { TenantId = c.Tenant, Title = "Jefe" };
        c.Db.JobPositions.AddRange(analyst, lead);
        c.Db.AuditEntries.Add(Entry(c.Tenant, At(12, 1), E1,
            new AuditChange("JobPositionId", analyst.Id.ToString(), lead.Id.ToString()),
            new AuditChange("HasFamilyDependents", "false", "true"),
            new AuditChange("HireDate", "2024-01-15", "2024-02-01")));
        await c.Db.SaveChangesAsync();

        var row = Assert.Single((await AuditQuery.SearchAsync(c.Db, c.Tenant, Filter(E1), 1, 50)).Rows);

        Assert.Equal("Modificación", row.Action);
        Assert.Equal("Legajo", row.EntityType);
        Assert.Equal("EMP-1 Ana Paz", row.Record);
        Assert.Equal(["Puesto: Analista → Jefe", "Tiene familiares a cargo: No → Sí", "Fecha de ingreso: 15/01/2024 → 01/02/2024"], row.Changes);
    }

    [Fact]
    public async Task role_and_user_ids_are_shown_by_name()
    {
        var c = await Setup();
        var role = new HumanFlow.Domain.Security.Role { TenantId = c.Tenant, Name = "Analista", Description = "x" };
        var user = new ApplicationUser { UserName = "ana@demo.test", Email = "ana@demo.test", TenantId = c.Tenant };
        c.Db.HumanFlowRoles.Add(role);
        c.Db.Users.Add(user);
        var entry = Entry(c.Tenant, At(12, 1), null, new AuditChange("RoleId", null, role.Id.ToString()), new AuditChange("UserId", null, user.Id));
        entry.EntityType = "UserTenantRole";
        entry.Action = AuditAction.Created;
        c.Db.AuditEntries.Add(entry);
        await c.Db.SaveChangesAsync();

        var filter = new AuditFilter(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null, "UserTenantRole", null);
        var row = Assert.Single((await AuditQuery.SearchAsync(c.Db, c.Tenant, filter, 1, 50)).Rows);

        Assert.Equal(["Rol: Analista", "Usuario: ana@demo.test"], row.Changes);
    }

    [Fact]
    public void fields_of_old_audit_entries_keep_their_spanish_names()
    {
        // Entradas anteriores a la moneda UYU usan los nombres viejos de campo
        Assert.Equal("En dólares", AuditLabels.Field("IsUSD"));
        Assert.Equal("Sueldo bruto (ARS)", AuditLabels.Field("GrossAmountARS"));
        Assert.Equal("Moneda", AuditLabels.Field("Currency"));
    }

    [Fact]
    public async Task unknown_field_falls_back_to_technical_name()
    {
        var c = await Setup();
        c.Db.AuditEntries.Add(Entry(c.Tenant, At(12, 1), E1, new AuditChange("CampoNuevo", null, "x")));
        await c.Db.SaveChangesAsync();

        var row = Assert.Single((await AuditQuery.SearchAsync(c.Db, c.Tenant, Filter(E1), 1, 50)).Rows);

        Assert.Equal(["CampoNuevo: (vacío) → x"], row.Changes);
    }

    [Fact]
    public async Task export_contains_filtered_rows_and_records_an_export_entry()
    {
        var c = await Setup();
        var auditor = new ApplicationUser { UserName = "auditor@ext.test", Email = "auditor@ext.test", TenantId = c.Tenant };
        c.Db.Users.Add(auditor);
        c.Db.AuditEntries.AddRange(Entry(c.Tenant, At(12, 1), E1), Entry(c.Tenant, At(12, 2), E1), Entry(c.Tenant, At(12, 2), E2));
        await c.Db.SaveChangesAsync();
        c.Db.SetActor(auditor.Id);

        var bytes = await AuditQuery.ExportAsync(c.Db, c.Tenant, Filter(E1));

        using var book = new XLWorkbook(new MemoryStream(bytes));
        var sheet = book.Worksheet("Auditoría");
        Assert.Equal(["Fecha y hora", "Operador", "Acción", "Tipo de dato", "Registro", "Cambios"],
            Enumerable.Range(1, 6).Select(i => sheet.Cell(1, i).GetString()));
        Assert.Equal(3, sheet.LastRowUsed()!.RowNumber()); // encabezado + 2 filas

        var export = Assert.Single(c.Db.AuditEntries.Where(a => a.Action == AuditAction.Exported));
        Assert.Equal(auditor.Id, export.UserId);
        Assert.Equal("auditor@ext.test", export.UserName);
        Assert.Equal(c.Tenant, export.TenantId);
    }
}
