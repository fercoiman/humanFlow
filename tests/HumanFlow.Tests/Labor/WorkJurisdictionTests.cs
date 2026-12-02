using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;

namespace HumanFlow.Tests.Labor;

public sealed class WorkJurisdictionTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static readonly WorkLocation Montevideo = new() { Id = Guid.NewGuid(), Name = "Montevideo", CountryCode = "UY", StateName = "Montevideo" };
    private static readonly WorkLocation BuenosAires = new() { Id = Guid.NewGuid(), Name = "Buenos Aires", CountryCode = "AR", StateName = "CABA" };

    private static Dictionary<Guid, WorkLocation> Locs(params WorkLocation[] l) => l.ToDictionary(x => x.Id);

    private static EmployeeWorkplace OnSite(WorkLocation l, DateOnly start, DateOnly? end = null)
        => new() { Mode = WorkMode.OnSite, WorkLocationId = l.Id, StartDate = start, EndDate = end };

    private static HolidayEntry H(DateOnly d, string country, string? state = null, bool dayOff = true)
        => new(d, country, state, dayOff);

    [Fact]
    public void on_site_uses_location_country_and_state()
    {
        var wp = OnSite(Montevideo, D(2026, 1, 1));
        Assert.Equal(new WorkJurisdiction("UY", "Montevideo"), WorkplaceRules.HolidayJurisdiction(wp, Locs(Montevideo), "AR"));
        Assert.Equal("UY", WorkplaceRules.LawCountry(wp, Locs(Montevideo), "AR"));
    }

    [Fact]
    public void remote_own_uses_own_country()
    {
        var wp = new EmployeeWorkplace { Mode = WorkMode.Remote, CountryCode = "ES", StateName = "Madrid", HolidaySource = HolidaySource.Own };
        Assert.Equal(new WorkJurisdiction("ES", "Madrid"), WorkplaceRules.HolidayJurisdiction(wp, Locs(), "AR"));
        Assert.Equal("ES", WorkplaceRules.LawCountry(wp, Locs(), "AR"));
    }

    [Fact]
    public void remote_with_location_takes_holidays_from_location_but_law_from_own_country()
    {
        var wp = new EmployeeWorkplace
        {
            Mode = WorkMode.Remote, CountryCode = "ES", StateName = "Madrid",
            HolidaySource = HolidaySource.Location, HolidayLocationId = Montevideo.Id
        };
        Assert.Equal(new WorkJurisdiction("UY", "Montevideo"), WorkplaceRules.HolidayJurisdiction(wp, Locs(Montevideo), "AR"));
        Assert.Equal("ES", WorkplaceRules.LawCountry(wp, Locs(Montevideo), "AR"));
    }

    [Fact]
    public void no_workplace_falls_back_to_tenant_country()
    {
        Assert.Equal(new WorkJurisdiction("AR", null), WorkplaceRules.HolidayJurisdiction(null, Locs(), "AR"));
        Assert.Equal("AR", WorkplaceRules.LawCountry(null, Locs(), "AR"));
        Assert.Equal("AR", WorkplaceRules.LawCountry(null, Locs(), null));
    }

    [Fact]
    public void inactive_location_still_resolves()
    {
        var closed = new WorkLocation { Id = Guid.NewGuid(), Name = "Cerrada", CountryCode = "UY", StateName = "Salto", IsActive = false };
        var wp = OnSite(closed, D(2025, 1, 1), D(2025, 12, 31));
        Assert.Equal(new WorkJurisdiction("UY", "Salto"), WorkplaceRules.HolidayJurisdiction(wp, Locs(closed), "AR"));
    }

    [Fact]
    public void provincial_holiday_matches_ignoring_accents()
    {
        var h = H(D(2026, 7, 6), "AR", "Cordoba");
        Assert.True(WorkplaceRules.Applies(h, new WorkJurisdiction("AR", "Córdoba")));
        Assert.False(WorkplaceRules.Applies(h, new WorkJurisdiction("AR", "Mendoza")));
        Assert.False(WorkplaceRules.Applies(h, new WorkJurisdiction("AR", null)));
        Assert.True(WorkplaceRules.Applies(H(D(2026, 7, 9), "AR"), new WorkJurisdiction("AR", "Córdoba")));
        Assert.False(WorkplaceRules.Applies(H(D(2026, 7, 18), "UY"), new WorkJurisdiction("AR", null)));
    }

    [Fact]
    public void at_returns_period_covering_date_with_inclusive_end()
    {
        var p1 = OnSite(BuenosAires, D(2026, 1, 1), D(2026, 6, 30));
        var p2 = OnSite(Montevideo, D(2026, 7, 1));
        var periods = new[] { p1, p2 };
        Assert.Same(p1, WorkplaceRules.At(periods, D(2026, 6, 30)));
        Assert.Same(p2, WorkplaceRules.At(periods, D(2026, 7, 1)));
        Assert.Null(WorkplaceRules.At(periods, D(2025, 12, 31)));
    }

    [Fact]
    public void non_working_days_are_resolved_per_period()
    {
        var periods = new[] { OnSite(BuenosAires, D(2026, 1, 1), D(2026, 6, 30)), OnSite(Montevideo, D(2026, 7, 1)) };
        var holidays = new[] { H(D(2026, 5, 25), "AR"), H(D(2026, 7, 9), "AR"), H(D(2026, 7, 18), "UY") };
        var set = WorkplaceRules.NonWorkingDays(periods, Locs(BuenosAires, Montevideo), holidays, "AR", D(2026, 1, 1), D(2026, 12, 31));
        Assert.Equal(new[] { D(2026, 5, 25), D(2026, 7, 18) }, set.OrderBy(d => d));
    }

    [Fact]
    public void gap_before_first_period_uses_tenant_country()
    {
        var periods = new[] { OnSite(Montevideo, D(2026, 3, 1)) };
        var holidays = new[] { H(D(2026, 2, 16), "AR"), H(D(2026, 2, 17), "UY"), H(D(2026, 7, 9), "AR") };
        var set = WorkplaceRules.NonWorkingDays(periods, Locs(Montevideo), holidays, "AR", D(2026, 1, 1), D(2026, 12, 31));
        Assert.Equal(new[] { D(2026, 2, 16) }, set.OrderBy(d => d));
    }

    [Fact]
    public void employee_without_periods_gets_tenant_holidays()
    {
        var holidays = new[] { H(D(2026, 5, 25), "AR"), H(D(2026, 7, 18), "UY") };
        var set = WorkplaceRules.NonWorkingDays([], Locs(), holidays, "AR", D(2026, 1, 1), D(2026, 12, 31));
        Assert.Equal(new[] { D(2026, 5, 25) }, set.OrderBy(d => d));
    }

    [Fact]
    public void holiday_with_is_day_off_false_is_ignored()
    {
        var holidays = new[] { H(D(2026, 1, 6), "UY", dayOff: false) };
        var set = WorkplaceRules.NonWorkingDays([OnSite(Montevideo, D(2026, 1, 1))], Locs(Montevideo), holidays, "AR", D(2026, 1, 1), D(2026, 12, 31));
        Assert.Empty(set);
    }

    [Fact]
    public void new_period_must_start_after_open_period()
    {
        var periods = new[] { OnSite(BuenosAires, D(2026, 1, 1)) };
        Assert.NotNull(WorkplaceRules.Overlap(periods, D(2026, 1, 1)));
        Assert.NotNull(WorkplaceRules.Overlap(periods, D(2025, 12, 1)));
        Assert.Null(WorkplaceRules.Overlap(periods, D(2026, 1, 2)));
        Assert.Null(WorkplaceRules.Overlap([], D(2020, 1, 1)));
    }
}
