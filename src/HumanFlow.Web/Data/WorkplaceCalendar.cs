using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data;

/// <summary>Lugar de trabajo de un empleado a lo largo del tiempo: qué feriados y qué ley laboral lo rigen en cada fecha.</summary>
public sealed class EmployeeCalendar(
    IReadOnlyList<EmployeeWorkplace> periods,
    IReadOnlyDictionary<Guid, WorkLocation> locations,
    IReadOnlyList<HolidayEntry> holidays,
    string? tenantCountry)
{
    public IReadOnlyList<EmployeeWorkplace> Periods { get; } = periods;
    public IReadOnlyDictionary<Guid, WorkLocation> Locations { get; } = locations;
    public string? TenantCountry { get; } = tenantCountry;

    public IReadOnlySet<DateOnly> NonWorkingDays(DateOnly from, DateOnly toInclusive)
        => WorkplaceRules.NonWorkingDays(Periods, Locations, holidays, TenantCountry, from, toInclusive);

    public string LawCountryAt(DateOnly date) => WorkplaceRules.LawCountry(WorkplaceRules.At(Periods, date), Locations, TenantCountry);

    public EmployeeWorkplace? Current(DateOnly today) => WorkplaceRules.At(Periods, today);
}

public static class WorkplaceCalendar
{
    /// <summary>Carga períodos del empleado, sedes del tenant (incluidas inactivas, que siguen valiendo en el historial) y feriados no hábiles.</summary>
    public static async Task<EmployeeCalendar> LoadAsync(ApplicationDbContext db, Guid tenantId, Guid employeeId)
    {
        var tenantCountry = await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.CountryCode).FirstOrDefaultAsync();
        var periods = await db.EmployeeWorkplaces
            .Where(w => w.TenantId == tenantId && w.EmployeeId == employeeId && !w.IsDeleted)
            .OrderBy(w => w.StartDate)
            .ToListAsync();
        var locations = await db.WorkLocations.Where(l => l.TenantId == tenantId).ToDictionaryAsync(l => l.Id);
        var holidays = await db.Holidays
            .Where(h => h.TenantId == tenantId && !h.IsDeleted && h.IsDayOff)
            .Select(h => new HolidayEntry(h.Date, h.CountryCode, h.StateName, h.IsDayOff))
            .ToListAsync();
        return new EmployeeCalendar(periods, locations, holidays, tenantCountry);
    }
}
