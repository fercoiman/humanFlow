using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using HumanFlow.Web.Data.Reports;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Reports;

/// <summary>Informes de dotación sobre datos históricos: lo que había en una fecha, no lo que hay hoy.</summary>
public sealed class HeadcountReportTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private sealed class Ctx
    {
        public required ApplicationDbContext Db { get; init; }
        public required Guid Tenant { get; init; }
        public required OrganizationUnit Sales { get; init; }
        public required OrganizationUnit Finance { get; init; }
        public required JobPosition Analyst { get; init; }
        public required WorkLocation Montevideo { get; init; }
        private int _n;

        public Employee Hire(DateOnly hire, OrganizationUnit? unit = null, EmployeeStatus status = EmployeeStatus.Active)
        {
            var e = new Employee
            {
                TenantId = Tenant, EmployeeNumber = $"EMP-{++_n:000}", FirstName = "Nombre", LastName = $"Apellido{_n}",
                HireDate = hire, Status = status, OrganizationUnitId = (unit ?? Sales).Id, JobPositionId = Analyst.Id
            };
            Db.Employees.Add(e);
            return e;
        }

        public void Exit(Employee e, DateOnly date, ExitType type = ExitType.Voluntary)
        {
            Db.TerminationRecords.Add(new TerminationRecord { TenantId = Tenant, EmployeeId = e.Id, ExitDate = date, ExitType = type });
            e.Status = EmployeeStatus.Terminated;
            e.TerminationDate = date;
        }

        public async Task<HeadcountReport> Load()
        {
            await Db.SaveChangesAsync();
            return await HeadcountReport.LoadAsync(Db, Tenant);
        }
    }

    private static async Task<Ctx> Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        var tenant = new Tenant { Name = "T", Slug = "t", CountryCode = "UY" };
        var sales = new OrganizationUnit { TenantId = tenant.Id, Name = "Ventas" };
        var finance = new OrganizationUnit { TenantId = tenant.Id, Name = "Finanzas" };
        var analyst = new JobPosition { TenantId = tenant.Id, Title = "Analista" };
        var mvd = new WorkLocation { TenantId = tenant.Id, Name = "Montevideo", CountryCode = "UY" };
        db.AddRange(tenant, sales, finance, analyst, mvd);
        await db.SaveChangesAsync();
        return new Ctx { Db = db, Tenant = tenant.Id, Sales = sales, Finance = finance, Analyst = analyst, Montevideo = mvd };
    }

    [Fact]
    public async Task active_at_past_date_differs_from_today()
    {
        var c = await Setup();
        var gone = c.Hire(D(2024, 1, 15));
        c.Exit(gone, D(2026, 6, 30));
        c.Hire(D(2025, 1, 1));
        var report = await c.Load();

        Assert.Equal(2, report.Active(D(2026, 1, 1), HeadcountFilter.None).Count);
        Assert.Single(report.Active(D(2026, 7, 1), HeadcountFilter.None));
    }

    [Fact]
    public async Task area_at_a_past_date_comes_from_position_history()
    {
        var c = await Setup();
        var moved = c.Hire(D(2025, 1, 1), c.Finance); // hoy está en Finanzas
        c.Db.PositionHistories.AddRange(
            new PositionHistory { TenantId = c.Tenant, EmployeeId = moved.Id, OrganizationUnitId = c.Sales.Id, JobPositionId = c.Analyst.Id, StartDate = D(2025, 1, 1), EndDate = D(2026, 4, 30) },
            new PositionHistory { TenantId = c.Tenant, EmployeeId = moved.Id, OrganizationUnitId = c.Finance.Id, JobPositionId = c.Analyst.Id, StartDate = D(2026, 5, 1) });
        var report = await c.Load();

        Assert.Equal([new GroupRow("Ventas", 1, 100m)], report.ByUnit(D(2026, 3, 1)));
        Assert.Equal([new GroupRow("Finanzas", 1, 100m)], report.ByUnit(D(2026, 6, 1)));
        Assert.Equal("Ventas", Assert.Single(report.Active(D(2026, 3, 1), HeadcountFilter.None)).Unit);
    }

    [Fact]
    public async Task filters_by_workplace_unit_and_position()
    {
        var c = await Setup();
        var onSite = c.Hire(D(2025, 1, 1), c.Sales);
        var remote = c.Hire(D(2025, 1, 1), c.Finance);
        c.Db.EmployeeWorkplaces.AddRange(
            new EmployeeWorkplace { TenantId = c.Tenant, EmployeeId = onSite.Id, StartDate = D(2025, 1, 1), Mode = WorkMode.OnSite, WorkLocationId = c.Montevideo.Id },
            new EmployeeWorkplace { TenantId = c.Tenant, EmployeeId = remote.Id, StartDate = D(2025, 1, 1), Mode = WorkMode.Remote, CountryCode = "ES" });
        var report = await c.Load();
        var at = D(2026, 1, 1);

        Assert.Equal(onSite.Id, Assert.Single(report.Active(at, new HeadcountFilter(c.Montevideo.Id, null, null))).EmployeeId);
        Assert.Equal(remote.Id, Assert.Single(report.Active(at, new HeadcountFilter(null, c.Finance.Id, null))).EmployeeId);
        Assert.Equal(2, report.Active(at, new HeadcountFilter(null, null, c.Analyst.Id)).Count);
        Assert.Equal([new GroupRow("Montevideo", 1, 50m), new GroupRow("Remoto", 1, 50m)], report.ByWorkplace(at).OrderBy(g => g.Label));
    }

    [Fact]
    public async Task exits_in_period_with_type_label()
    {
        var c = await Setup();
        var a = c.Hire(D(2020, 1, 1));
        var b = c.Hire(D(2025, 6, 1));
        c.Exit(a, D(2026, 3, 15), ExitType.Involuntary);
        c.Exit(b, D(2026, 5, 2));
        var report = await c.Load();

        var exit = Assert.Single(report.Exits(D(2026, 3, 1), D(2026, 3, 31)));
        Assert.Equal(a.Id, exit.EmployeeId);
        Assert.Equal(D(2026, 3, 15), exit.ExitDate);
        Assert.Equal("Despido sin justa causa", exit.ExitType);
        Assert.Equal("5 a 10 años", exit.SeniorityAtExit);
        Assert.Equal("Ventas", exit.Unit);
    }

    [Fact]
    public async Task monthly_counts_and_rate()
    {
        var c = await Setup();
        var staff = Enumerable.Range(0, 10).Select(_ => c.Hire(D(2025, 1, 1))).ToList();
        c.Exit(staff[0], D(2026, 3, 15), ExitType.Involuntary);
        var report = await c.Load();

        var months = report.Monthly(D(2026, 3, 1), 3);
        Assert.Equal([D(2026, 1, 1), D(2026, 2, 1), D(2026, 3, 1)], months.Select(m => m.Month));
        Assert.Equal([10, 10, 9], months.Select(m => m.HeadcountAtEnd));
        Assert.Equal(new MonthRow(D(2026, 3, 1), 9, 1, 10.5m, 0, 1), months[2]);
        Assert.Equal(0m, months[0].TurnoverRate);
        Assert.Equal(10.1m, report.AnnualTurnover(D(2026, 3, 1)));
    }

    [Fact]
    public async Task seniority_uses_recognized_date()
    {
        var c = await Setup();
        var veteran = c.Hire(D(2025, 1, 1));
        veteran.SeniorityDate = D(2015, 1, 1);
        c.Hire(D(2025, 1, 1));
        var report = await c.Load();

        var bands = report.BySeniority(D(2026, 1, 1));
        Assert.Equal(5, bands.Count);
        Assert.Equal(1, bands.Single(b => b.Label == "Más de 10 años").Count);
        Assert.Equal(1, bands.Single(b => b.Label == "1 a 3 años").Count);
        Assert.Equal(0, bands.Single(b => b.Label == "Menos de 1 año").Count);
    }

    [Fact]
    public async Task drafts_and_deleted_do_not_count()
    {
        var c = await Setup();
        c.Hire(D(2025, 1, 1));
        c.Hire(D(2025, 1, 1), status: EmployeeStatus.Draft);
        c.Hire(D(2025, 1, 1)).IsDeleted = true;
        var report = await c.Load();

        Assert.Single(report.Active(D(2026, 1, 1), HeadcountFilter.None));
    }

    [Fact]
    public async Task on_leave_counts_as_active_and_is_flagged()
    {
        var c = await Setup();
        var e = c.Hire(D(2025, 1, 1));
        c.Db.EmployeeLeaves.Add(new EmployeeLeave { TenantId = c.Tenant, EmployeeId = e.Id, StartDate = D(2025, 12, 20), ReturnDate = D(2026, 1, 5) });
        var report = await c.Load();

        Assert.True(Assert.Single(report.Active(D(2026, 1, 1), HeadcountFilter.None)).OnLeave);
        Assert.False(Assert.Single(report.Active(D(2026, 1, 5), HeadcountFilter.None)).OnLeave);
    }

    [Fact]
    public async Task hires_count_new_hires_and_rehires_in_the_period()
    {
        var c = await Setup();
        c.Hire(D(2026, 3, 2));
        c.Hire(D(2026, 2, 27));
        var back = c.Hire(D(2020, 1, 10));
        c.Exit(back, D(2024, 5, 31));
        c.Db.EmployeeEvents.Add(new EmployeeEvent
        {
            TenantId = c.Tenant, EmployeeId = back.Id, EventType = EmployeeEventTypes.Rehired, Title = "Reingreso",
            OccurredAt = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero)
        });
        var report = await c.Load();

        Assert.Equal(2, report.HiresBetween(D(2026, 3, 1), D(2026, 3, 31)));
    }

    [Fact]
    public async Task exits_carry_their_category_and_options_list_the_catalogs()
    {
        var c = await Setup();
        c.Exit(c.Hire(D(2020, 1, 1)), D(2026, 3, 15), ExitType.DismissalForCause);
        var report = await c.Load();

        Assert.Equal(HumanFlow.Domain.Reports.ExitCategory.Involuntary, Assert.Single(report.Exits(D(2026, 3, 1), D(2026, 3, 31))).Category);
        Assert.Equal(["Finanzas", "Ventas"], report.UnitOptions.Select(o => o.Name));
        Assert.Equal(["Analista"], report.PositionOptions.Select(o => o.Name));
        Assert.Equal([(c.Montevideo.Id, "Montevideo")], report.WorkplaceOptions);
    }

    [Fact]
    public async Task exit_of_an_employee_without_hire_date_does_not_break_the_report()
    {
        // Legajo viejo sin fecha de ingreso, dado de baja este mes
        var c = await Setup();
        var old = c.Hire(D(2020, 1, 1));
        old.HireDate = null;
        c.Exit(old, D(2026, 3, 10));
        var report = await c.Load();

        var exit = Assert.Single(report.Exits(D(2026, 3, 1), D(2026, 3, 31)));
        Assert.Equal("Menos de 1 año", exit.SeniorityAtExit);
        Assert.Empty(report.Active(D(2026, 3, 5), HeadcountFilter.None));
    }

    [Fact]
    public async Task terminated_without_a_termination_record_uses_its_termination_date()
    {
        var c = await Setup();
        var e = c.Hire(D(2024, 1, 1));
        e.Status = EmployeeStatus.Terminated;
        e.TerminationDate = D(2025, 6, 30);
        var report = await c.Load();

        Assert.Single(report.Active(D(2025, 6, 30), HeadcountFilter.None));
        Assert.Empty(report.Active(D(2025, 7, 1), HeadcountFilter.None));
    }

    [Fact]
    public async Task rehired_employee_is_counted_again()
    {
        var c = await Setup();
        var e = c.Hire(D(2020, 1, 10));
        c.Exit(e, D(2024, 5, 31));
        e.Status = EmployeeStatus.Active;
        c.Db.EmployeeEvents.Add(new EmployeeEvent
        {
            TenantId = c.Tenant, EmployeeId = e.Id, EventType = EmployeeEventTypes.Rehired, Title = "Reingreso",
            OccurredAt = new DateTimeOffset(2025, 2, 1, 12, 0, 0, TimeSpan.Zero)
        });
        var report = await c.Load();

        Assert.Empty(report.Active(D(2024, 12, 1), HeadcountFilter.None));
        Assert.Single(report.Active(D(2026, 1, 1), HeadcountFilter.None));
    }
}
