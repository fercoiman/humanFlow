using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using HumanFlow.Web.Data.Reports;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Reports;

/// <summary>Ausentes, saldo de vacaciones y ausentismo, con días hábiles según el lugar de trabajo.</summary>
public sealed class LeaveReportTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private sealed class Ctx
    {
        public required ApplicationDbContext Db { get; init; }
        public required Guid Tenant { get; init; }
        private int _n;

        public Employee Hire(DateOnly hire)
        {
            var e = new Employee
            {
                TenantId = Tenant, EmployeeNumber = $"EMP-{++_n:000}", FirstName = "Nombre", LastName = $"Apellido{_n}",
                HireDate = hire, Status = EmployeeStatus.Active
            };
            Db.Employees.Add(e);
            return e;
        }

        public void Leave(Employee e, LeaveType type, DateOnly start, DateOnly? ret, DateOnly? expected = null)
            => Db.EmployeeLeaves.Add(new EmployeeLeave
            {
                TenantId = Tenant, EmployeeId = e.Id, Type = type, StartDate = start, ReturnDate = ret, ExpectedReturnDate = expected
            });

        public async Task<LeaveReport> Load()
        {
            await Db.SaveChangesAsync();
            return await LeaveReport.LoadAsync(Db, Tenant);
        }
    }

    private static async Task<Ctx> Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        var tenant = new Tenant { Name = "T", Slug = "t", CountryCode = "AR" };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        return new Ctx { Db = db, Tenant = tenant.Id };
    }

    [Fact]
    public async Task absences_overlap_the_period_and_count_working_days()
    {
        var c = await Setup();
        c.Leave(c.Hire(D(2024, 1, 1)), LeaveType.Sickness, D(2026, 3, 30), D(2026, 4, 6));
        var report = await c.Load();

        var row = Assert.Single(report.Absences(D(2026, 3, 1), D(2026, 3, 31), null));
        Assert.Equal(2, row.WorkingDaysInPeriod); // lunes 30 y martes 31
        Assert.Equal("Enfermedad", row.TypeLabel);
        Assert.Empty(report.Absences(D(2026, 3, 1), D(2026, 3, 31), LeaveType.Vacation));
    }

    [Fact]
    public async Task return_day_is_not_absent()
    {
        var c = await Setup();
        c.Leave(c.Hire(D(2024, 1, 1)), LeaveType.Study, D(2026, 3, 2), D(2026, 3, 4));
        var report = await c.Load();

        Assert.Empty(report.Absences(D(2026, 3, 4), D(2026, 3, 4), null));
        Assert.Single(report.Absences(D(2026, 3, 3), D(2026, 3, 3), null));
    }

    [Fact]
    public async Task open_leave_counts_until_cutoff()
    {
        var c = await Setup();
        c.Leave(c.Hire(D(2024, 1, 1)), LeaveType.Sickness, D(2026, 3, 2), null);
        var report = await c.Load();

        Assert.Equal(5, Assert.Single(report.Absences(D(2026, 3, 2), D(2026, 3, 6), null)).WorkingDaysInPeriod);
    }

    [Fact]
    public async Task holiday_inside_leave_is_not_lost()
    {
        var c = await Setup();
        c.Db.Holidays.Add(new Holiday { TenantId = c.Tenant, CountryCode = "AR", Date = D(2026, 3, 24), Name = "Día de la Memoria", IsDayOff = true });
        c.Leave(c.Hire(D(2024, 1, 1)), LeaveType.Sickness, D(2026, 3, 23), D(2026, 3, 26));
        var report = await c.Load();

        Assert.Equal(2, Assert.Single(report.Absences(D(2026, 3, 1), D(2026, 3, 31), null)).WorkingDaysInPeriod);
        Assert.Equal([new LostDaysRow("Enfermedad", 2)], report.LostDaysByType(D(2026, 3, 1), D(2026, 3, 31)));
    }

    [Fact]
    public async Task vacation_balance_ar_uses_seniority_and_convention()
    {
        var c = await Setup();
        c.Db.TenantLaborSettings.Add(new TenantLaborSettings { TenantId = c.Tenant, ExtraVacationDays = 3 });
        var e = c.Hire(D(2020, 3, 1));
        c.Leave(e, LeaveType.Vacation, D(2026, 11, 2), D(2026, 11, 12));
        var report = await c.Load();

        var row = Assert.Single(report.VacationBalances(2026));
        Assert.Equal(24, row.Entitled);
        Assert.Equal(10, row.Taken);
        Assert.Equal(14, row.Pending);
    }

    [Fact]
    public async Task vacation_balance_uruguay_uses_uruguayan_rule()
    {
        // Licencia generada en 2025 (5 años cumplidos al 31/12 → 21 días), gozada en noviembre de 2026
        var c = await Setup();
        var mvd = new WorkLocation { TenantId = c.Tenant, Name = "Montevideo", CountryCode = "UY" };
        c.Db.WorkLocations.Add(mvd);
        var e = c.Hire(D(2020, 3, 1));
        c.Db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = c.Tenant, EmployeeId = e.Id, StartDate = D(2020, 3, 1), Mode = WorkMode.OnSite, WorkLocationId = mvd.Id });
        c.Leave(e, LeaveType.Vacation, D(2026, 11, 2), D(2026, 11, 12));
        var report = await c.Load();

        var row = Assert.Single(report.VacationBalances(2025));
        Assert.Equal(21, row.Entitled);
        Assert.Equal(9, row.Taken);      // 02 al 11/11 sin el domingo 08/11
        Assert.Equal(12, row.Pending);
    }

    [Fact]
    public async Task vacation_balance_without_rule_for_other_countries()
    {
        var c = await Setup();
        var panama = new WorkLocation { TenantId = c.Tenant, Name = "Panamá", CountryCode = "PA" };
        c.Db.WorkLocations.Add(panama);
        var e = c.Hire(D(2020, 3, 1));
        c.Db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = c.Tenant, EmployeeId = e.Id, StartDate = D(2020, 3, 1), Mode = WorkMode.OnSite, WorkLocationId = panama.Id });
        var report = await c.Load();

        var row = Assert.Single(report.VacationBalances(2026));
        Assert.Null(row.Entitled);
        Assert.Null(row.Pending);
    }

    [Fact]
    public async Task absenteeism_excludes_vacation_and_computes_rate()
    {
        var c = await Setup();
        var a = c.Hire(D(2025, 1, 1));
        c.Hire(D(2025, 1, 1));
        c.Leave(a, LeaveType.Sickness, D(2026, 2, 2), D(2026, 2, 6));   // lun a jue: 4 días
        c.Leave(a, LeaveType.Vacation, D(2026, 2, 9), D(2026, 2, 14));  // no cuenta
        var report = await c.Load();

        var feb = report.Absenteeism(D(2026, 2, 1), 1).Single();
        Assert.Equal(new AbsenteeismMonth(D(2026, 2, 1), 4, 4, 40, 10.0m), feb);
    }

    [Fact]
    public async Task month_without_staff_has_zero_rate()
    {
        var c = await Setup();
        var report = await c.Load();

        Assert.All(report.Absenteeism(D(2026, 2, 1), 3), m => Assert.Equal(0m, m.Rate));
        Assert.Empty(report.VacationBalances(2026));
    }
}
