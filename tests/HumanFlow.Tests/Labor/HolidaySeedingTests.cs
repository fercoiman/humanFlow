using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Labor;

public sealed class HolidaySeedingTests
{
    private static ApplicationDbContext NewDb()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        return db;
    }

    private static async Task<Guid> NewTenant(ApplicationDbContext db, string country = "AR")
    {
        var t = new Tenant { Name = "T", Slug = "t-" + Guid.NewGuid().ToString("N")[..6], CountryCode = country };
        db.Tenants.Add(t);
        await db.SaveChangesAsync();
        return t.Id;
    }

    [Fact]
    public async Task uy_seed_sets_country_code()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db);
        var added = await TenantSetup.SeedNationalHolidaysAsync(db, tenant, "UY", 2026);
        Assert.Equal(UruguayHolidays.Generate(2026).Count, added);
        Assert.All(db.Holidays, h => Assert.Equal("UY", h.CountryCode));
        Assert.All(db.Holidays, h => Assert.Equal(h.Kind == HolidayKind.National, h.IsDayOff));
    }

    [Fact]
    public async Task ar_seed_not_blocked_by_uy_holidays_same_year()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db);
        await TenantSetup.SeedNationalHolidaysAsync(db, tenant, "UY", 2026);
        var added = await TenantSetup.SeedNationalHolidaysAsync(db, tenant, "AR", 2026);
        Assert.Equal(ArgentinaHolidays.Generate(2026).Count, added);
        // 1/1 existe para ambos países
        Assert.Equal(2, db.Holidays.Count(h => h.Date == new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public async Task seed_is_idempotent()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db);
        await TenantSetup.SeedNationalHolidaysAsync(db, tenant, "AR", 2026);
        Assert.Equal(0, await TenantSetup.SeedNationalHolidaysAsync(db, tenant, "AR", 2026));
    }

    [Fact]
    public async Task unsupported_country_seeds_nothing()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db);
        Assert.Equal(0, await TenantSetup.SeedNationalHolidaysAsync(db, tenant, "KN", 2026));
    }

    [Fact]
    public async Task jurisdiction_countries_include_locations_and_remote()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db, "AR");
        db.WorkLocations.Add(new WorkLocation { TenantId = tenant, Name = "Montevideo", CountryCode = "UY" });
        db.WorkLocations.Add(new WorkLocation { TenantId = tenant, Name = "Vieja", CountryCode = "CL", IsActive = false });
        db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = tenant, EmployeeId = Guid.NewGuid(), StartDate = new(2026, 1, 1), Mode = WorkMode.Remote, CountryCode = "ES" });
        db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = tenant, EmployeeId = Guid.NewGuid(), StartDate = new(2025, 1, 1), EndDate = new(2025, 12, 31), Mode = WorkMode.Remote, CountryCode = "PA" });
        await db.SaveChangesAsync();

        var countries = await TenantSetup.JurisdictionCountriesAsync(db, tenant);
        Assert.Equal(new[] { "AR", "ES", "UY" }, countries.OrderBy(c => c));
    }

    [Fact]
    public async Task copy_previous_year_copies_only_selected_country_and_skips_existing()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db);
        db.Holidays.AddRange(
            new Holiday { TenantId = tenant, CountryCode = "KN", Date = new(2026, 9, 19), Name = "Independence Day" },
            new Holiday { TenantId = tenant, CountryCode = "KN", StateName = "Nevis", Date = new(2026, 8, 3), Name = "Culturama", Kind = HolidayKind.Local, IsDayOff = false },
            new Holiday { TenantId = tenant, CountryCode = "KN", Date = new(2024, 2, 29), Name = "Bisiesto" },
            new Holiday { TenantId = tenant, CountryCode = "UY", Date = new(2026, 7, 18), Name = "Jura" },
            new Holiday { TenantId = tenant, CountryCode = "KN", Date = new(2027, 9, 19), Name = "Ya cargado" });
        await db.SaveChangesAsync();

        var copied = await TenantSetup.CopyPreviousYearAsync(db, tenant, "KN", 2027);

        Assert.Equal(1, copied);
        var c = Assert.Single(db.Holidays.Where(h => h.Date == new DateOnly(2027, 8, 3)));
        Assert.Equal(("KN", "Nevis", HolidayKind.Local, false), (c.CountryCode, c.StateName, c.Kind, c.IsDayOff));
        Assert.DoesNotContain(db.Holidays, h => h.CountryCode == "UY" && h.Date.Year == 2027);
    }

    [Fact]
    public async Task copy_previous_year_skips_february_29()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db);
        db.Holidays.Add(new Holiday { TenantId = tenant, CountryCode = "KN", Date = new(2024, 2, 29), Name = "Bisiesto" });
        await db.SaveChangesAsync();
        Assert.Equal(0, await TenantSetup.CopyPreviousYearAsync(db, tenant, "KN", 2025));
    }

    [Fact]
    public async Task copy_previous_year_refuses_countries_with_generator()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db);
        await TenantSetup.SeedNationalHolidaysAsync(db, tenant, "AR", 2026);
        Assert.Equal(0, await TenantSetup.CopyPreviousYearAsync(db, tenant, "AR", 2027));
        Assert.DoesNotContain(db.Holidays, h => h.Date.Year == 2027);
    }

    [Fact]
    public async Task jurisdiction_countries_include_inactive_locations_still_in_use()
    {
        using var db = NewDb();
        var tenant = await NewTenant(db, "AR");
        var closed = new WorkLocation { TenantId = tenant, Name = "Montevideo", CountryCode = "UY", IsActive = false };
        var remoteSource = new WorkLocation { TenantId = tenant, Name = "Santiago", CountryCode = "CL", IsActive = false };
        db.WorkLocations.AddRange(closed, remoteSource);
        db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = tenant, EmployeeId = Guid.NewGuid(), StartDate = new(2026, 1, 1), WorkLocationId = closed.Id });
        db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = tenant, EmployeeId = Guid.NewGuid(), StartDate = new(2026, 1, 1), Mode = WorkMode.Remote, CountryCode = "ES",
                                                          HolidaySource = HolidaySource.Location, HolidayLocationId = remoteSource.Id });
        await db.SaveChangesAsync();

        var countries = await TenantSetup.JurisdictionCountriesAsync(db, tenant);
        Assert.Equal(new[] { "AR", "CL", "ES", "UY" }, countries.OrderBy(c => c));
    }
}
