using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Employees;

public sealed class WorkplaceCalendarTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static async Task<(ApplicationDbContext db, Guid tenant, Guid employee)> Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        var t = new Tenant { Name = "T", Slug = "t", CountryCode = "AR" };
        db.Tenants.Add(t);
        db.Holidays.Add(new Holiday { TenantId = t.Id, Date = D(2026, 5, 25), Name = "25 de Mayo", CountryCode = "AR" });
        db.Holidays.Add(new Holiday { TenantId = t.Id, Date = D(2026, 7, 18), Name = "Jura", CountryCode = "UY" });
        db.Holidays.Add(new Holiday { TenantId = t.Id, Date = D(2026, 6, 19), Name = "Artigas", CountryCode = "UY", IsDayOff = false });
        await db.SaveChangesAsync();
        return (db, t.Id, Guid.NewGuid());
    }

    [Fact]
    public async Task employee_without_workplace_gets_tenant_holidays()
    {
        var (db, tenant, emp) = await Setup();
        var cal = await WorkplaceCalendar.LoadAsync(db, tenant, emp);
        Assert.Equal(new[] { D(2026, 5, 25) }, cal.NonWorkingDays(D(2026, 1, 1), D(2026, 12, 31)).OrderBy(d => d));
        Assert.Equal("AR", cal.LawCountryAt(D(2026, 7, 1)));
        Assert.Null(cal.Current(D(2026, 7, 1)));
    }

    [Fact]
    public async Task uy_holiday_does_not_affect_ar_employee()
    {
        var (db, tenant, emp) = await Setup();
        var ba = new WorkLocation { TenantId = tenant, Name = "BA", CountryCode = "AR" };
        db.WorkLocations.Add(ba);
        db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = tenant, EmployeeId = emp, StartDate = D(2026, 1, 1), WorkLocationId = ba.Id });
        await db.SaveChangesAsync();
        var cal = await WorkplaceCalendar.LoadAsync(db, tenant, emp);
        Assert.DoesNotContain(D(2026, 7, 18), cal.NonWorkingDays(D(2026, 1, 1), D(2026, 12, 31)));
    }

    [Fact]
    public async Task law_country_follows_period_at_date()
    {
        var (db, tenant, emp) = await Setup();
        var mvd = new WorkLocation { TenantId = tenant, Name = "MVD", CountryCode = "UY", IsActive = false };
        db.WorkLocations.Add(mvd);
        db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = tenant, EmployeeId = emp, StartDate = D(2026, 7, 1), WorkLocationId = mvd.Id });
        db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = tenant, EmployeeId = Guid.NewGuid(), StartDate = D(2026, 1, 1), Mode = WorkMode.Remote, CountryCode = "ES" });
        await db.SaveChangesAsync();
        var cal = await WorkplaceCalendar.LoadAsync(db, tenant, emp);
        Assert.Equal("AR", cal.LawCountryAt(D(2026, 6, 30)));
        Assert.Equal("UY", cal.LawCountryAt(D(2026, 7, 1)));
        Assert.Single(cal.Periods);
        Assert.Equal(new[] { D(2026, 5, 25), D(2026, 7, 18) }, cal.NonWorkingDays(D(2026, 1, 1), D(2026, 12, 31)).OrderBy(d => d));
    }
}
