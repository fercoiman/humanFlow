using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data;

/// <summary>Datos de un período de lugar de trabajo (alta, cambio o corrección).</summary>
public sealed record WorkplaceInput(
    DateOnly StartDate,
    WorkMode Mode,
    Guid? WorkLocationId,
    string? CountryCode,
    string? StateName,
    Guid? CityId,
    HolidaySource HolidaySource,
    Guid? HolidayLocationId,
    string? Notes);

/// <summary>
/// Historial del lugar de trabajo de un empleado. Cada cambio cierra el período vigente (EndDate inclusivo)
/// y abre uno nuevo; solo el último período se puede corregir o borrar.
/// </summary>
public static class WorkplaceService
{
    public const string NoWorkplace = "sin asignar";

    /// <summary>Valida los datos de un lugar de trabajo sin guardar (p. ej. antes de crear el legajo). Null si son válidos.</summary>
    public static async Task<string?> ValidateAsync(ApplicationDbContext db, Guid tenantId, WorkplaceInput input)
        => Validate(input, await LocationsAsync(db, tenantId));

    /// <summary>Registra un nuevo lugar de trabajo. Devuelve null si se guardó o el mensaje de error.</summary>
    public static async Task<string?> ChangeAsync(ApplicationDbContext db, Guid tenantId, Guid employeeId,
        WorkplaceInput input, string? overrideReason)
    {
        if (!await db.Employees.AnyAsync(e => e.Id == employeeId && e.TenantId == tenantId && !e.IsDeleted))
            return "El legajo no existe.";
        var periods = await PeriodsAsync(db, tenantId, employeeId);
        var locations = await LocationsAsync(db, tenantId);
        var tenantCountry = await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.CountryCode).FirstOrDefaultAsync();

        if (Validate(input, locations) is { } invalid) return invalid;
        if (WorkplaceRules.Overlap(periods, input.StartDate) is { } overlap) return overlap;

        var open = periods.LastOrDefault(p => p.EndDate is null);
        var current = WorkplaceRules.At(periods, input.StartDate.AddDays(-1)) ?? open;
        var lawCountry = WorkplaceRules.LawCountry(current, locations, tenantCountry);
        var warnings = WorkplaceRules.ChangeWarnings(lawCountry, isFirstAssignment: periods.Count == 0);
        var reason = string.IsNullOrWhiteSpace(overrideReason) ? null : overrideReason.Trim();
        if (warnings.Count > 0 && reason is null)
            return $"{string.Join(" ", warnings)} Indique el motivo para registrar el cambio igual.";

        if (open is not null)
        {
            open.EndDate = input.StartDate.AddDays(-1);
            open.UpdatedAt = DateTimeOffset.UtcNow;
        }
        var period = new EmployeeWorkplace { TenantId = tenantId, EmployeeId = employeeId, OverrideReason = reason };
        Apply(period, input);
        db.EmployeeWorkplaces.Add(period);

        var before = current is null ? NoWorkplace : Describe(current, locations);
        db.EmployeeEvents.Add(new EmployeeEvent
        {
            TenantId = tenantId, EmployeeId = employeeId, EventType = EmployeeEventTypes.WorkplaceChanged,
            Title = $"Lugar de trabajo: {before} → {Describe(period, locations)}",
            Description = $"Desde el {input.StartDate:dd/MM/yyyy}." + (reason is null ? "" : $" Motivo: {reason}")
        });
        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>Corrige el último período (no advierte art. 66). Su fecha desde debe ser posterior a la del período anterior.</summary>
    public static async Task<string?> UpdateLastAsync(ApplicationDbContext db, Guid tenantId, Guid periodId, WorkplaceInput input)
    {
        var (period, previous, error) = await LastAsync(db, tenantId, periodId);
        if (error is not null) return error;
        var locations = await LocationsAsync(db, tenantId);
        // La sede ya asignada sigue valiendo aunque se haya desactivado
        if (Validate(input, locations, keepLocations: [period!.WorkLocationId, period.HolidayLocationId]) is { } invalid) return invalid;
        if (previous is not null && input.StartDate <= previous.StartDate)
            return $"La fecha desde debe ser posterior al {previous.StartDate:dd/MM/yyyy} (inicio del lugar anterior).";

        var before = Describe(period, locations);
        Apply(period, input);
        period.UpdatedAt = DateTimeOffset.UtcNow;
        if (previous is not null)
        {
            previous.EndDate = input.StartDate.AddDays(-1);
            previous.UpdatedAt = DateTimeOffset.UtcNow;
        }
        db.EmployeeEvents.Add(new EmployeeEvent
        {
            TenantId = tenantId, EmployeeId = period.EmployeeId, EventType = EmployeeEventTypes.WorkplaceChanged,
            Title = "Lugar de trabajo corregido",
            Description = $"{before} → {Describe(period, locations)}, desde el {input.StartDate:dd/MM/yyyy}."
        });
        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>Borra el último período y reabre el anterior.</summary>
    public static async Task<string?> DeleteLastAsync(ApplicationDbContext db, Guid tenantId, Guid periodId)
    {
        var (period, previous, error) = await LastAsync(db, tenantId, periodId);
        if (error is not null) return error;
        var locations = await LocationsAsync(db, tenantId);

        period!.IsDeleted = true;
        period.UpdatedAt = DateTimeOffset.UtcNow;
        if (previous is not null)
        {
            previous.EndDate = null;
            previous.UpdatedAt = DateTimeOffset.UtcNow;
        }
        db.EmployeeEvents.Add(new EmployeeEvent
        {
            TenantId = tenantId, EmployeeId = period.EmployeeId, EventType = EmployeeEventTypes.WorkplaceChanged,
            Title = "Lugar de trabajo corregido",
            Description = $"Se borró el período {Describe(period, locations)} desde el {period.StartDate:dd/MM/yyyy}. "
                        + (previous is null ? "El legajo queda sin lugar asignado." : $"Vuelve a regir {Describe(previous, locations)}.")
        });
        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>Lugar vigente en la fecha de cada legajo no borrado (un período con inicio futuro todavía no rige).</summary>
    public static async Task<Dictionary<Guid, EmployeeWorkplace>> CurrentByEmployeeAsync(ApplicationDbContext db, Guid tenantId, DateOnly date)
    {
        var periods = await db.EmployeeWorkplaces
            .Where(w => w.TenantId == tenantId && !w.IsDeleted && w.StartDate <= date && (w.EndDate == null || w.EndDate >= date)
                        && db.Employees.Any(e => e.Id == w.EmployeeId && !e.IsDeleted))
            .ToListAsync();
        return periods.GroupBy(w => w.EmployeeId)
                      .ToDictionary(g => g.Key, g => g.OrderByDescending(w => w.StartDate).First());
    }

    /// <summary>"Montevideo – Casa central" o "Remoto · España (Madrid) · feriados de Montevideo – Casa central".</summary>
    public static string Describe(EmployeeWorkplace wp, IReadOnlyDictionary<Guid, WorkLocation> locations)
    {
        string LocationName(Guid? id) => id is { } x && locations.TryGetValue(x, out var l) ? l.Name : "(ubicación borrada)";
        if (wp.Mode == WorkMode.OnSite) return LocationName(wp.WorkLocationId);

        var text = $"Remoto · {TenantCountries.NameOf(wp.CountryCode)}";
        if (!string.IsNullOrWhiteSpace(wp.StateName)) text += $" ({wp.StateName})";
        if (wp.HolidaySource == HolidaySource.Location) text += $" · feriados de {LocationName(wp.HolidayLocationId)}";
        return text;
    }

    private static string? Validate(WorkplaceInput input, IReadOnlyDictionary<Guid, WorkLocation> locations,
        IReadOnlyCollection<Guid?>? keepLocations = null)
    {
        // Una sede borrada nunca se puede elegir; una inactiva solo si ya estaba asignada
        bool Usable(Guid? id) => id is { } x && locations.TryGetValue(x, out var l) && !l.IsDeleted
                                 && (l.IsActive || keepLocations?.Contains(x) == true);
        if (input.StartDate == default) return "La fecha desde es obligatoria.";
        if (input.Mode == WorkMode.OnSite)
            return Usable(input.WorkLocationId) ? null : "Elija una sede activa.";
        if (string.IsNullOrWhiteSpace(input.CountryCode)) return "Indique el país desde el que trabaja.";
        if (input.HolidaySource == HolidaySource.Location && !Usable(input.HolidayLocationId))
            return "Elija la sede activa de la que toma los feriados.";
        return null;
    }

    private static void Apply(EmployeeWorkplace p, WorkplaceInput input)
    {
        static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        var remote = input.Mode == WorkMode.Remote;
        p.StartDate = input.StartDate;
        p.Mode = input.Mode;
        p.WorkLocationId = remote ? null : input.WorkLocationId;
        p.CountryCode = remote ? input.CountryCode : null;
        p.StateName = remote ? Clean(input.StateName) : null;
        p.CityId = remote ? input.CityId : null;
        p.HolidaySource = remote ? input.HolidaySource : HolidaySource.Own;
        p.HolidayLocationId = remote && input.HolidaySource == HolidaySource.Location ? input.HolidayLocationId : null;
        p.Notes = Clean(input.Notes);
    }

    private static async Task<(EmployeeWorkplace? Period, EmployeeWorkplace? Previous, string? Error)> LastAsync(
        ApplicationDbContext db, Guid tenantId, Guid periodId)
    {
        var period = await db.EmployeeWorkplaces.FirstOrDefaultAsync(w => w.Id == periodId && w.TenantId == tenantId && !w.IsDeleted);
        if (period is null) return (null, null, "El período no existe.");
        var periods = await PeriodsAsync(db, tenantId, period.EmployeeId);
        if (periods[^1].Id != period.Id) return (null, null, "Solo se puede corregir o borrar el último lugar de trabajo.");
        return (period, periods.Count > 1 ? periods[^2] : null, null);
    }

    private static Task<List<EmployeeWorkplace>> PeriodsAsync(ApplicationDbContext db, Guid tenantId, Guid employeeId)
        => db.EmployeeWorkplaces
             .Where(w => w.TenantId == tenantId && w.EmployeeId == employeeId && !w.IsDeleted)
             .OrderBy(w => w.StartDate)
             .ToListAsync();

    private static async Task<IReadOnlyDictionary<Guid, WorkLocation>> LocationsAsync(ApplicationDbContext db, Guid tenantId)
        => await db.WorkLocations.Where(l => l.TenantId == tenantId).ToDictionaryAsync(l => l.Id);
}
