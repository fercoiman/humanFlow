using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data;

/// <summary>Configuración inicial de un tenant: roles base con sus permisos por defecto.</summary>
public static class TenantSetup
{
    public const string AdminRoleName   = "Administrador RRHH";
    public const string AnalystRoleName = "Analista RRHH";
    public const string AuditorRoleName = "Auditor";

    /// <summary>Crea los roles base del tenant (Administrador RRHH es el admin del tenant) y les asigna permisos.</summary>
    public static async Task<Role> CreateBaseRolesAsync(ApplicationDbContext db, Guid tenantId)
    {
        var admin   = new Role { TenantId = tenantId, Name = AdminRoleName,   Description = "Gestiona usuarios, roles, legajos, contactos y datos maestros del tenant.", IsSystemRole = true, SystemKey = SystemRoleKeys.TenantAdmin };
        var analyst = new Role { TenantId = tenantId, Name = AnalystRoleName, Description = "Opera el legajo y mantiene datos de empleados y contactos.", IsSystemRole = true };
        var auditor = new Role { TenantId = tenantId, Name = AuditorRoleName, Description = "Consulta información sin editarla.", IsSystemRole = true };
        db.HumanFlowRoles.AddRange(admin, analyst, auditor);
        await db.SaveChangesAsync();

        void Grant(Role role, IEnumerable<string> keys)
            => db.RolePermissions.AddRange(keys.Select(k => new RolePermission { RoleId = role.Id, PermissionKey = k }));
        Grant(admin,   Permissions.All.Select(p => p.Key));
        // El analista es el operador auditado: no ve la auditoría
        Grant(analyst, Permissions.All.Where(p => !p.Key.StartsWith("compensation.") && p.Key != Permissions.AuditRead).Select(p => p.Key));
        Grant(auditor, Permissions.All.Where(p => !p.IsManage).Select(p => p.Key));
        await db.SaveChangesAsync();
        return admin;
    }

    /// <summary>
    /// Tenants creados antes de la auditoría: el rol de sistema Auditor recibe "Ver auditoría" si no lo tiene.
    /// </summary>
    public static async Task EnsureAuditorCanReadAuditAsync(ApplicationDbContext db)
    {
        var missing = await db.HumanFlowRoles
            .Where(r => r.IsSystemRole && !r.IsDeleted && r.Name == AuditorRoleName
                        && !db.RolePermissions.Any(rp => rp.RoleId == r.Id && rp.PermissionKey == Permissions.AuditRead))
            .Select(r => r.Id)
            .ToListAsync();
        if (missing.Count == 0) return;
        db.RolePermissions.AddRange(missing.Select(id => new RolePermission { RoleId = id, PermissionKey = Permissions.AuditRead }));
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Tenants creados antes de los informes: los roles de sistema Analista RRHH y Auditor reciben "Ver informes".
    /// </summary>
    public static async Task EnsureSystemRolesCanReadReportsAsync(ApplicationDbContext db)
    {
        string[] names = [AnalystRoleName, AuditorRoleName];
        var missing = await db.HumanFlowRoles
            .Where(r => r.IsSystemRole && !r.IsDeleted && names.Contains(r.Name)
                        && !db.RolePermissions.Any(rp => rp.RoleId == r.Id && rp.PermissionKey == Permissions.ReportsRead))
            .Select(r => r.Id)
            .ToListAsync();
        if (missing.Count == 0) return;
        db.RolePermissions.AddRange(missing.Select(id => new RolePermission { RoleId = id, PermissionKey = Permissions.ReportsRead }));
        await db.SaveChangesAsync();
    }

    /// <summary>Países con generador de feriados nacionales.</summary>
    public static readonly IReadOnlySet<string> SeedableCountries = new HashSet<string> { "AR", "UY" };

    /// <summary>
    /// Carga los feriados nacionales del país (AR o UY) para el año sin duplicar fechas ya cargadas de ese país
    /// (a nivel nacional). Los feriados quedan como no hábiles; los días no laborables / feriados laborables,
    /// como hábiles (son optativos para el empleador). Para otros países no carga nada.
    /// </summary>
    public static async Task<int> SeedNationalHolidaysAsync(ApplicationDbContext db, Guid tenantId, string countryCode, int year)
    {
        IReadOnlyList<HolidayDefinition> definitions = countryCode switch
        {
            "AR" => ArgentinaHolidays.Generate(year),
            "UY" => UruguayHolidays.Generate(year),
            _ => []
        };
        if (definitions.Count == 0) return 0;

        var from = new DateOnly(year, 1, 1);
        var to   = new DateOnly(year, 12, 31);
        var existing = (await db.Holidays
                .Where(h => h.TenantId == tenantId && !h.IsDeleted && h.CountryCode == countryCode && h.StateName == null
                            && h.Date >= from && h.Date <= to)
                .Select(h => h.Date)
                .ToListAsync())
            .ToHashSet();

        var added = 0;
        foreach (var d in definitions.Where(d => !existing.Contains(d.Date)))
        {
            db.Holidays.Add(new Holiday
            {
                TenantId = tenantId, CountryCode = countryCode, Date = d.Date, Name = d.Name, Kind = d.Kind,
                IsDayOff = d.Kind == HolidayKind.National
            });
            added++;
        }
        if (added > 0) await db.SaveChangesAsync();
        return added;
    }

    /// <summary>Países cuyos feriados pueden regir a alguien del tenant: país del tenant, sedes activas y remotos vigentes.</summary>
    public static async Task<IReadOnlySet<string>> JurisdictionCountriesAsync(ApplicationDbContext db, Guid tenantId)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tenantCountry = await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.CountryCode).FirstOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(tenantCountry)) result.Add(tenantCountry);
        // Sedes activas y sedes (aun inactivas) que rigen a alguien hoy: en la sede o como fuente de feriados de un remoto
        var openPeriods = db.EmployeeWorkplaces.Where(w => w.TenantId == tenantId && !w.IsDeleted && w.EndDate == null);
        result.UnionWith(await db.WorkLocations
            .Where(l => l.TenantId == tenantId && !l.IsDeleted
                        && (l.IsActive || openPeriods.Any(w => w.WorkLocationId == l.Id || w.HolidayLocationId == l.Id)))
            .Select(l => l.CountryCode).ToListAsync());
        result.UnionWith((await db.EmployeeWorkplaces
            .Where(w => w.TenantId == tenantId && !w.IsDeleted && w.EndDate == null && w.Mode == WorkMode.Remote && w.CountryCode != null)
            .Select(w => w.CountryCode).ToListAsync())!);
        return result;
    }

    /// <summary>
    /// Copia al año indicado los feriados del país cargados el año anterior (misma fecha, nombre, tipo, provincia y
    /// condición de no hábil), salteando los que ya existen y el 29/2. Los feriados móviles deben corregirse a mano.
    /// </summary>
    public static async Task<int> CopyPreviousYearAsync(ApplicationDbContext db, Guid tenantId, string countryCode, int year)
    {
        // Países con generador: los feriados móviles se cargan con "Cargar feriados nacionales", no copiando fechas
        if (SeedableCountries.Contains(countryCode)) return 0;
        var all = await db.Holidays
            .Where(h => h.TenantId == tenantId && !h.IsDeleted && h.CountryCode == countryCode
                        && h.Date >= new DateOnly(year - 1, 1, 1) && h.Date <= new DateOnly(year, 12, 31))
            .ToListAsync();
        var existing = all.Where(h => h.Date.Year == year)
                          .Select(h => (h.Date, State: h.StateName ?? ""))
                          .ToHashSet();

        var copied = 0;
        foreach (var h in all.Where(h => h.Date.Year == year - 1))
        {
            if (h.Date.Month == 2 && h.Date.Day == 29) continue;
            var date = new DateOnly(year, h.Date.Month, h.Date.Day);
            if (!existing.Add((date, h.StateName ?? ""))) continue;
            db.Holidays.Add(new Holiday
            {
                TenantId = tenantId, CountryCode = countryCode, StateName = h.StateName,
                Date = date, Name = h.Name, Kind = h.Kind, IsDayOff = h.IsDayOff
            });
            copied++;
        }
        if (copied > 0) await db.SaveChangesAsync();
        return copied;
    }
}
