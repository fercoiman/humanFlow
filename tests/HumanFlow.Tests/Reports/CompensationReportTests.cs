using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using HumanFlow.Web.Data.Reports;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Reports;

/// <summary>Nómina, masa salarial, aumentos y sueldos por puesto: moneda local y USD, sin mezclar monedas.</summary>
public sealed class CompensationReportTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private sealed class Ctx
    {
        public required ApplicationDbContext Db { get; init; }
        public required Guid Tenant { get; init; }
        public required JobPosition Analyst { get; init; }
        public required JobPosition Lead { get; init; }
        private int _n;

        public Employee Hire(DateOnly hire, JobPosition? position = null)
        {
            var e = new Employee
            {
                TenantId = Tenant, EmployeeNumber = $"EMP-{++_n:000}", FirstName = "Nombre", LastName = $"Apellido{_n}",
                HireDate = hire, Status = EmployeeStatus.Active, JobPositionId = (position ?? Analyst).Id
            };
            Db.Employees.Add(e);
            return e;
        }

        public void Pay(Employee e, DateOnly from, decimal local, decimal usd, Currency localCurrency = Currency.ARS,
            SalaryChangeReason reason = SalaryChangeReason.Revision)
            => Db.SalaryHistories.Add(new SalaryHistory
            {
                TenantId = Tenant, EmployeeId = e.Id, EffectiveDate = from, Currency = localCurrency, LocalCurrency = localCurrency,
                GrossAmount = local, GrossAmountLocal = local, GrossAmountUSD = usd, ExchangeRate = local / usd, ChangeReason = reason
            });

        public async Task<CompensationReport> Load()
        {
            await Db.SaveChangesAsync();
            return await CompensationReport.LoadAsync(Db, Tenant);
        }
    }

    private static async Task<Ctx> Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        var tenant = new Tenant { Name = "T", Slug = "t", CountryCode = "AR" };
        var analyst = new JobPosition { TenantId = tenant.Id, Title = "Analista" };
        var lead = new JobPosition { TenantId = tenant.Id, Title = "Jefe" };
        db.AddRange(tenant, analyst, lead);
        await db.SaveChangesAsync();
        return new Ctx { Db = db, Tenant = tenant.Id, Analyst = analyst, Lead = lead };
    }

    [Fact]
    public async Task salary_in_force_on_boundaries()
    {
        var c = await Setup();
        var e = c.Hire(D(2025, 1, 1));
        c.Pay(e, D(2025, 1, 1), 1_000_000, 1_000, reason: SalaryChangeReason.Ingreso);
        c.Pay(e, D(2026, 3, 1), 1_200_000, 1_100);
        var report = await c.Load();

        Assert.Equal(1_000_000m, Assert.Single(report.Payroll(D(2026, 2, 28))).Local);
        Assert.Equal(1_200_000m, Assert.Single(report.Payroll(D(2026, 3, 1))).Local);
    }

    [Fact]
    public async Task employee_without_salary_is_listed_and_not_summed()
    {
        var c = await Setup();
        c.Pay(c.Hire(D(2025, 1, 1)), D(2025, 1, 1), 1_000_000, 1_000);
        c.Hire(D(2025, 1, 1));
        var report = await c.Load();

        var rows = report.Payroll(D(2026, 1, 1));
        Assert.Equal(2, rows.Count);
        Assert.Single(rows, r => r.Local is null && r.Usd is null && r.LocalCurrency is null);
        Assert.Equal([new CurrencyTotal(Currency.ARS, 1, 1_000_000m, 1_000m)], report.Totals(D(2026, 1, 1)));
    }

    [Fact]
    public async Task totals_never_mix_currencies()
    {
        var c = await Setup();
        c.Pay(c.Hire(D(2025, 1, 1)), D(2025, 1, 1), 1_000_000, 1_000);
        c.Pay(c.Hire(D(2025, 1, 1)), D(2025, 1, 1), 80_000, 2_000, Currency.UYU);
        var report = await c.Load();

        var totals = report.Totals(D(2026, 1, 1));
        Assert.Equal(2, totals.Count);
        Assert.Contains(new CurrencyTotal(Currency.ARS, 1, 1_000_000m, 1_000m), totals);
        Assert.Contains(new CurrencyTotal(Currency.UYU, 1, 80_000m, 2_000m), totals);
        Assert.Equal(3_000m, totals.Sum(t => t.Usd));
    }

    [Fact]
    public async Task monthly_payroll_follows_hires_and_exits()
    {
        var c = await Setup();
        var a = c.Hire(D(2025, 1, 1));
        c.Pay(a, D(2025, 1, 1), 1_000_000, 1_000);
        var b = c.Hire(D(2026, 2, 10));
        c.Pay(b, D(2026, 2, 10), 2_000_000, 2_000);
        c.Db.TerminationRecords.Add(new TerminationRecord { TenantId = c.Tenant, EmployeeId = a.Id, ExitDate = D(2026, 3, 15), ExitType = ExitType.Voluntary });
        a.Status = EmployeeStatus.Terminated;
        var report = await c.Load();

        var months = report.Monthly(D(2026, 3, 1), 3);
        Assert.Equal([D(2026, 1, 1), D(2026, 2, 1), D(2026, 3, 1)], months.Select(m => m.Month));
        Assert.Equal([1_000m, 3_000m, 2_000m], months.Select(m => m.Usd));
        Assert.Equal([1, 2, 1], months.Select(m => m.Employees));
    }

    [Fact]
    public async Task raises_exclude_hiring_salary_and_compute_percent()
    {
        var c = await Setup();
        var e = c.Hire(D(2025, 1, 1));
        c.Pay(e, D(2025, 1, 1), 100, 100, reason: SalaryChangeReason.Ingreso);
        c.Pay(e, D(2026, 3, 1), 110, 105, reason: SalaryChangeReason.Paritaria);
        var report = await c.Load();

        var raise = Assert.Single(report.Raises(D(2025, 1, 1), D(2026, 12, 31)));
        Assert.Equal("Paritaria", raise.Reason);
        Assert.Equal(10.0m, raise.LocalPercent);
        Assert.Equal(5.0m, raise.UsdPercent);
        Assert.Equal(100m, raise.PreviousLocal);
    }

    [Fact]
    public async Task raise_after_a_currency_change_keeps_the_previous_currency()
    {
        var c = await Setup();
        var e = c.Hire(D(2025, 1, 1));
        c.Pay(e, D(2025, 1, 1), 80_000, 2_000, Currency.UYU, SalaryChangeReason.Ingreso);
        c.Pay(e, D(2026, 3, 1), 1_500_000, 1_500, Currency.ARS);
        var report = await c.Load();

        var raise = Assert.Single(report.Raises(D(2026, 1, 1), D(2026, 12, 31)));
        Assert.Equal(Currency.UYU, raise.PreviousLocalCurrency);
        Assert.Equal(Currency.ARS, raise.LocalCurrency);
        Assert.Null(raise.LocalPercent);
        Assert.Equal(-25.0m, raise.UsdPercent);
    }

    [Fact]
    public async Task by_position_uses_position_at_date()
    {
        var c = await Setup();
        var promoted = c.Hire(D(2025, 1, 1), c.Lead); // hoy es Jefe
        c.Db.PositionHistories.AddRange(
            new PositionHistory { TenantId = c.Tenant, EmployeeId = promoted.Id, JobPositionId = c.Analyst.Id, StartDate = D(2025, 1, 1), EndDate = D(2026, 4, 30) },
            new PositionHistory { TenantId = c.Tenant, EmployeeId = promoted.Id, JobPositionId = c.Lead.Id, StartDate = D(2026, 5, 1) });
        c.Pay(promoted, D(2025, 1, 1), 1_000_000, 1_000);
        c.Pay(c.Hire(D(2025, 1, 1)), D(2025, 1, 1), 3_000_000, 3_000);
        var report = await c.Load();

        var analysts = Assert.Single(report.ByPosition(D(2026, 3, 1)));
        Assert.Equal(new PositionPayRow("Analista", Currency.ARS, 2, 1_000_000m, 2_000_000m, 3_000_000m, 1_000m, 2_000m, 3_000m), analysts);
    }
}
