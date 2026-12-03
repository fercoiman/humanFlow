using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Employees;

public sealed class WorkplaceServiceTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private sealed record Ctx(ApplicationDbContext Db, Guid Tenant, Guid Employee, WorkLocation BuenosAires, WorkLocation Montevideo);

    private static async Task<Ctx> Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        var t = new Tenant { Name = "T", Slug = "t", CountryCode = "AR" };
        db.Tenants.Add(t);
        var e = new Employee { TenantId = t.Id, EmployeeNumber = "EMP-1", FirstName = "Ana", LastName = "Paz", HireDate = D(2024, 1, 15) };
        db.Employees.Add(e);
        var ba = new WorkLocation { TenantId = t.Id, Name = "Buenos Aires", CountryCode = "AR", StateName = "CABA" };
        var mvd = new WorkLocation { TenantId = t.Id, Name = "Montevideo – Casa central", CountryCode = "UY", StateName = "Montevideo" };
        db.WorkLocations.AddRange(ba, mvd);
        await db.SaveChangesAsync();
        return new Ctx(db, t.Id, e.Id, ba, mvd);
    }

    private static WorkplaceInput OnSite(WorkLocation l, DateOnly start) => new(start, WorkMode.OnSite, l.Id, null, null, null, HolidaySource.Own, null, null);

    private static List<EmployeeWorkplace> Periods(Ctx c)
        => c.Db.EmployeeWorkplaces.Where(w => w.EmployeeId == c.Employee && !w.IsDeleted).OrderBy(w => w.StartDate).ToList();

    [Fact]
    public async Task change_closes_open_period_and_opens_new()
    {
        var c = await Setup();
        Assert.Null(await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2024, 1, 15)), null));
        Assert.Null(await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2026, 3, 1)), "Traslado pedido por el empleado"));

        var p = Periods(c);
        Assert.Equal(2, p.Count);
        Assert.Equal(D(2026, 2, 28), p[0].EndDate);
        Assert.Null(p[1].EndDate);
        Assert.Equal(c.Montevideo.Id, p[1].WorkLocationId);
        Assert.Equal("Traslado pedido por el empleado", p[1].OverrideReason);
    }

    [Fact]
    public async Task change_rejects_a_deleted_location()
    {
        // Formulario abierto con una sede que otro usuario borró mientras tanto
        var c = await Setup();
        c.BuenosAires.IsDeleted = true;
        await c.Db.SaveChangesAsync();

        var error = await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2024, 1, 15)), null);

        Assert.Equal("Elija una sede activa.", error);
        Assert.Empty(Periods(c));
    }

    [Fact]
    public async Task validate_checks_the_workplace_before_the_employee_exists()
    {
        // El alta valida el lugar antes de crear el legajo, para no dejar un legajo a medias
        var c = await Setup();
        c.Montevideo.IsActive = false;
        await c.Db.SaveChangesAsync();

        Assert.Null(await WorkplaceService.ValidateAsync(c.Db, c.Tenant, OnSite(c.BuenosAires, D(2026, 1, 5))));
        Assert.Equal("Elija una sede activa.", await WorkplaceService.ValidateAsync(c.Db, c.Tenant, OnSite(c.Montevideo, D(2026, 1, 5))));
        Assert.Equal("Indique el país desde el que trabaja.", await WorkplaceService.ValidateAsync(c.Db, c.Tenant,
            new WorkplaceInput(D(2026, 1, 5), WorkMode.Remote, null, null, null, null, HolidaySource.Own, null, null)));
    }

    [Fact]
    public void first_assignment_has_no_art66_warning()
        => Assert.Empty(WorkplaceRules.ChangeWarnings("AR", isFirstAssignment: true));

    [Fact]
    public async Task ar_change_warns_art66()
    {
        var w = Assert.Single(WorkplaceRules.ChangeWarnings("AR", isFirstAssignment: false));
        Assert.Contains("art. 66 LCT", w);

        var c = await Setup();
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2024, 1, 15)), null);
        var error = await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2026, 3, 1)), null);
        Assert.NotNull(error);
        Assert.Contains("motivo", error, StringComparison.OrdinalIgnoreCase);
        Assert.Single(Periods(c));
    }

    [Fact]
    public async Task uy_change_has_no_warning()
    {
        Assert.Empty(WorkplaceRules.ChangeWarnings("UY", isFirstAssignment: false));
        var c = await Setup();
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2024, 1, 15)), null);
        Assert.Null(await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2026, 3, 1)), null));
    }

    [Fact]
    public async Task cannot_start_before_open_period()
    {
        var c = await Setup();
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2026, 1, 1)), null);
        Assert.NotNull(await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2026, 1, 1)), null));
        Assert.Single(Periods(c));
    }

    [Fact]
    public async Task only_last_period_can_be_deleted_and_previous_reopens()
    {
        var c = await Setup();
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2024, 1, 15)), null);
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2026, 3, 1)), null);
        var p = Periods(c);

        Assert.NotNull(await WorkplaceService.DeleteLastAsync(c.Db, c.Tenant, p[0].Id));
        Assert.Null(await WorkplaceService.DeleteLastAsync(c.Db, c.Tenant, p[1].Id));

        var left = Assert.Single(Periods(c));
        Assert.Equal(p[0].Id, left.Id);
        Assert.Null(left.EndDate);
    }

    [Fact]
    public async Task update_last_moves_start_and_previous_end()
    {
        var c = await Setup();
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2024, 1, 15)), null);
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2026, 3, 1)), null);
        var p = Periods(c);

        Assert.NotNull(await WorkplaceService.UpdateLastAsync(c.Db, c.Tenant, p[0].Id, OnSite(c.Montevideo, D(2024, 2, 1))));
        Assert.NotNull(await WorkplaceService.UpdateLastAsync(c.Db, c.Tenant, p[1].Id, OnSite(c.BuenosAires, D(2024, 1, 15))));
        Assert.Null(await WorkplaceService.UpdateLastAsync(c.Db, c.Tenant, p[1].Id, OnSite(c.BuenosAires, D(2026, 4, 1))));

        p = Periods(c);
        Assert.Equal(D(2026, 3, 31), p[0].EndDate);
        Assert.Equal(D(2026, 4, 1), p[1].StartDate);
    }

    [Fact]
    public async Task inactive_location_rejected_for_new_assignment()
    {
        var c = await Setup();
        c.Montevideo.IsActive = false;
        await c.Db.SaveChangesAsync();
        Assert.NotNull(await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2026, 1, 1)), null));
        var remote = new WorkplaceInput(D(2026, 1, 1), WorkMode.Remote, null, "ES", "Madrid", null, HolidaySource.Location, c.Montevideo.Id, null);
        Assert.NotNull(await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, remote, null));
        Assert.Empty(Periods(c));
    }

    [Fact]
    public async Task remote_requires_country()
    {
        var c = await Setup();
        var remote = new WorkplaceInput(D(2026, 1, 1), WorkMode.Remote, null, null, null, null, HolidaySource.Own, null, null);
        Assert.NotNull(await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, remote, null));
    }

    [Fact]
    public async Task event_is_recorded()
    {
        var c = await Setup();
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2024, 1, 15)), null);
        var remote = new WorkplaceInput(D(2026, 3, 1), WorkMode.Remote, null, "ES", "Madrid", null, HolidaySource.Location, c.Montevideo.Id, null);
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, remote, "Se muda a Madrid");

        var events = c.Db.EmployeeEvents.Where(e => e.EventType == EmployeeEventTypes.WorkplaceChanged).ToList();
        Assert.Equal(2, events.Count);
        Assert.Contains(events, e => e.Title == "Lugar de trabajo: sin asignar → Buenos Aires");
        var moved = Assert.Single(events, e => e.Title == "Lugar de trabajo: Buenos Aires → Remoto · España (Madrid) · feriados de Montevideo – Casa central");
        Assert.Contains("Motivo: Se muda a Madrid", moved.Description);
    }

    [Fact]
    public void describe_remote_own()
    {
        var wp = new EmployeeWorkplace { Mode = WorkMode.Remote, CountryCode = "PA" };
        Assert.Equal("Remoto · Panamá", WorkplaceService.Describe(wp, new Dictionary<Guid, WorkLocation>()));
    }

    [Fact]
    public async Task current_by_employee_uses_period_in_force_today_not_future_one()
    {
        var c = await Setup();
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2024, 1, 15)), null);
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.BuenosAires, D(2027, 1, 4)), null);

        var current = await WorkplaceService.CurrentByEmployeeAsync(c.Db, c.Tenant, D(2026, 12, 1));
        Assert.Equal(c.Montevideo.Id, current[c.Employee].WorkLocationId);
        current = await WorkplaceService.CurrentByEmployeeAsync(c.Db, c.Tenant, D(2027, 1, 4));
        Assert.Equal(c.BuenosAires.Id, current[c.Employee].WorkLocationId);
    }

    [Fact]
    public async Task current_by_employee_skips_deleted_employees()
    {
        var c = await Setup();
        await WorkplaceService.ChangeAsync(c.Db, c.Tenant, c.Employee, OnSite(c.Montevideo, D(2024, 1, 15)), null);
        c.Db.Employees.Single(e => e.Id == c.Employee).IsDeleted = true;
        await c.Db.SaveChangesAsync();
        Assert.Empty(await WorkplaceService.CurrentByEmployeeAsync(c.Db, c.Tenant, D(2026, 12, 1)));
    }
}
