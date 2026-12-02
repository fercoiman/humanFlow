using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Employees.Import;
using HumanFlow.Domain.Organization;

namespace HumanFlow.Domain.Labor;

/// <summary>Lugar cuyos feriados rigen a un empleado: país (ISO alfa-2) y provincia/estado opcional.</summary>
public sealed record WorkJurisdiction(string CountryCode, string? StateName);

/// <summary>Feriado reducido a lo que importa para resolver días no hábiles.</summary>
public sealed record HolidayEntry(DateOnly Date, string CountryCode, string? StateName, bool IsDayOff);

/// <summary>Reglas puras del lugar de trabajo: qué feriados y qué ley laboral rigen a un empleado en cada fecha.</summary>
public static class WorkplaceRules
{
    private const string DefaultCountry = "AR";

    /// <summary>Período vigente en la fecha (<see cref="EmployeeWorkplace.EndDate"/> inclusivo), o null si cae en un hueco.</summary>
    public static EmployeeWorkplace? At(IReadOnlyList<EmployeeWorkplace> periods, DateOnly date)
        => periods.Where(p => p.StartDate <= date && (p.EndDate is null || p.EndDate >= date))
                  .OrderByDescending(p => p.StartDate)
                  .FirstOrDefault();

    /// <summary>Jurisdicción de feriados. Sin período rige el país del tenant.</summary>
    public static WorkJurisdiction HolidayJurisdiction(EmployeeWorkplace? wp,
        IReadOnlyDictionary<Guid, WorkLocation> locations, string? tenantCountry)
    {
        var fallback = new WorkJurisdiction(TenantOrDefault(tenantCountry), null);
        if (wp is null) return fallback;

        var locationId = wp.Mode == WorkMode.OnSite ? wp.WorkLocationId
                       : wp.HolidaySource == HolidaySource.Location ? wp.HolidayLocationId
                       : null;
        if (locationId is { } id)
            return locations.TryGetValue(id, out var loc) ? new WorkJurisdiction(loc.CountryCode, loc.StateName) : fallback;

        return string.IsNullOrWhiteSpace(wp.CountryCode) ? fallback : new WorkJurisdiction(wp.CountryCode, wp.StateName);
    }

    /// <summary>País cuya ley laboral rige: donde la persona trabaja (sede o país del remoto), aunque tome feriados de una sede.</summary>
    public static string LawCountry(EmployeeWorkplace? wp,
        IReadOnlyDictionary<Guid, WorkLocation> locations, string? tenantCountry)
    {
        if (wp is null) return TenantOrDefault(tenantCountry);
        if (wp.Mode == WorkMode.OnSite)
            return wp.WorkLocationId is { } id && locations.TryGetValue(id, out var loc) ? loc.CountryCode : TenantOrDefault(tenantCountry);
        return string.IsNullOrWhiteSpace(wp.CountryCode) ? TenantOrDefault(tenantCountry) : wp.CountryCode;
    }

    /// <summary>El feriado es día libre en la jurisdicción: mismo país y, si es provincial, misma provincia (sin distinguir acentos ni mayúsculas).</summary>
    public static bool Applies(HolidayEntry h, WorkJurisdiction j)
        => h.IsDayOff
           && string.Equals(h.CountryCode, j.CountryCode, StringComparison.OrdinalIgnoreCase)
           && (string.IsNullOrWhiteSpace(h.StateName)
               || EmployeeImport.Normalize(h.StateName) == EmployeeImport.Normalize(j.StateName));

    /// <summary>Días no hábiles por feriado entre las fechas (ambas inclusive), resolviendo el lugar vigente en cada día.</summary>
    public static IReadOnlySet<DateOnly> NonWorkingDays(IReadOnlyList<EmployeeWorkplace> periods,
        IReadOnlyDictionary<Guid, WorkLocation> locations, IReadOnlyList<HolidayEntry> holidays,
        string? tenantCountry, DateOnly from, DateOnly toInclusive)
    {
        var result = new HashSet<DateOnly>();
        var byDate = holidays.Where(h => h.IsDayOff && h.Date >= from && h.Date <= toInclusive)
                             .GroupBy(h => h.Date);
        foreach (var day in byDate)
        {
            var j = HolidayJurisdiction(At(periods, day.Key), locations, tenantCountry);
            if (day.Any(h => Applies(h, j))) result.Add(day.Key);
        }
        return result;
    }

    /// <summary>Error si el nuevo período no empieza después del período abierto; null si es válido.</summary>
    public static string? Overlap(IReadOnlyList<EmployeeWorkplace> periods, DateOnly newStart)
    {
        var last = periods.OrderByDescending(p => p.StartDate).FirstOrDefault();
        return last is not null && newStart <= last.StartDate
            ? $"La fecha desde debe ser posterior al {last.StartDate:dd/MM/yyyy} (inicio del lugar de trabajo vigente)."
            : null;
    }

    public const string Art66Warning =
        "Cambio del lugar de trabajo (art. 66 LCT): no puede alterar condiciones esenciales del contrato ni causar perjuicio material o moral al trabajador.";

    /// <summary>Advertencias al cambiar el lugar de trabajo: art. 66 LCT si hoy rige la ley argentina y no es la primera asignación.</summary>
    public static IReadOnlyList<string> ChangeWarnings(string? currentLawCountry, bool isFirstAssignment)
        => !isFirstAssignment && LeaveCompliance.AppliesArgentineLaw(currentLawCountry) ? [Art66Warning] : [];

    private static string TenantOrDefault(string? tenantCountry)
        => string.IsNullOrWhiteSpace(tenantCountry) ? DefaultCountry : tenantCountry;
}
