using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using HumanFlow.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data.Auditing;

/// <summary>Filtros de la pantalla de auditoría. Las fechas son días UTC, ambos inclusive.</summary>
public sealed record AuditFilter(DateOnly From, DateOnly To, string? UserId, Guid? EmployeeId, string? EntityType, AuditAction? Action);

/// <summary>Fila lista para mostrar o exportar, en español.</summary>
public sealed record AuditRow(DateTimeOffset OccurredAt, string UserName, string Action, string EntityType, string? Record, IReadOnlyList<string> Changes);

/// <summary>Consulta y exportación de la auditoría de un tenant.</summary>
public static partial class AuditQuery
{
    private const string Empty = "(vacío)";

    /// <summary>Campos con el id de otro registro: se muestran por su nombre.</summary>
    private static readonly HashSet<string> EmployeeRefs = ["EmployeeId", "ManagerEmployeeId"];
    private static readonly HashSet<string> NameRefs = ["JobPositionId", "OrganizationUnitId", "WorkLocationId", "HolidayLocationId", "RoleId"];
    private static readonly HashSet<string> UserRefs = ["UserId"];

    public static async Task<(IReadOnlyList<AuditRow> Rows, int Total)> SearchAsync(
        ApplicationDbContext db, Guid tenantId, AuditFilter filter, int page, int pageSize)
    {
        var query = Filtered(db, tenantId, filter);
        var total = await query.CountAsync();
        var entries = await query.OrderByDescending(a => a.OccurredAt)
            .Skip((Math.Max(page, 1) - 1) * pageSize).Take(pageSize).ToListAsync();
        return (await ToRowsAsync(db, tenantId, entries), total);
    }

    /// <summary>Todo lo filtrado en un .xlsx. La exportación queda registrada en la auditoría.</summary>
    public static async Task<byte[]> ExportAsync(ApplicationDbContext db, Guid tenantId, AuditFilter filter)
    {
        var entries = await Filtered(db, tenantId, filter).OrderByDescending(a => a.OccurredAt).ToListAsync();
        var rows = await ToRowsAsync(db, tenantId, entries);

        using var book = new XLWorkbook();
        var sheet = book.Worksheets.Add("Auditoría");
        string[] headers = ["Fecha y hora", "Operador", "Acción", "Tipo de dato", "Registro", "Cambios"];
        for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
        sheet.Row(1).Style.Font.Bold = true;
        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            sheet.Cell(r + 2, 1).Value = row.OccurredAt.UtcDateTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + " UTC";
            sheet.Cell(r + 2, 2).Value = row.UserName;
            sheet.Cell(r + 2, 3).Value = row.Action;
            sheet.Cell(r + 2, 4).Value = row.EntityType;
            sheet.Cell(r + 2, 5).Value = row.Record ?? "";
            sheet.Cell(r + 2, 6).Value = string.Join("\n", row.Changes);
            sheet.Cell(r + 2, 6).Style.Alignment.WrapText = true;
        }
        sheet.Columns(1, 5).AdjustToContents();
        sheet.Column(6).Width = 80;

        using var stream = new MemoryStream();
        book.SaveAs(stream);

        db.AuditEntries.Add(new AuditEntry
        {
            TenantId   = tenantId,
            OccurredAt = DateTimeOffset.UtcNow,
            UserId     = db.ActorUserId,
            UserName   = await ActorNameAsync(db) ?? AuditEntry.SystemUserName,
            Action     = AuditAction.Exported,
            EntityType = nameof(AuditEntry),
            EntityId   = "export",
            EmployeeId = filter.EmployeeId,
            Summary    = $"{rows.Count} registros",
            Changes    = AuditChange.Serialize(FilterChanges(filter))
        });
        await db.SaveChangesAsync();

        return stream.ToArray();
    }

    private static IQueryable<AuditEntry> Filtered(ApplicationDbContext db, Guid tenantId, AuditFilter f)
    {
        var from = new DateTimeOffset(f.From.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var to   = new DateTimeOffset(f.To.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var query = db.AuditEntries.Where(a => a.TenantId == tenantId && a.OccurredAt >= from && a.OccurredAt < to);
        if (f.UserId is not null)     query = query.Where(a => a.UserId == f.UserId);
        if (f.EmployeeId is not null) query = query.Where(a => a.EmployeeId == f.EmployeeId);
        if (f.EntityType is not null) query = query.Where(a => a.EntityType == f.EntityType);
        if (f.Action is not null)     query = query.Where(a => a.Action == f.Action);
        return query;
    }

    private static async Task<IReadOnlyList<AuditRow>> ToRowsAsync(ApplicationDbContext db, Guid tenantId, List<AuditEntry> entries)
    {
        var parsed = entries.Select(e => (Entry: e, Changes: AuditChange.Parse(e.Changes))).ToList();
        var names = await NamesAsync(db, tenantId, parsed.SelectMany(p => p.Changes));
        return parsed.Select(p => new AuditRow(
            p.Entry.OccurredAt,
            p.Entry.UserName,
            AuditLabels.Action(p.Entry.Action),
            AuditLabels.Entity(p.Entry.EntityType),
            p.Entry.Summary,
            p.Changes.Select(c => Describe(p.Entry.Action, c, names)).ToList())).ToList();
    }

    private static string Describe(AuditAction action, AuditChange change, IReadOnlyDictionary<Guid, string> names)
    {
        var field = AuditLabels.Field(change.Field);
        string Show(string? value) => value is null ? Empty : Display(change.Field, value, names);
        return action switch
        {
            AuditAction.Created  => $"{field}: {Show(change.New)}",
            AuditAction.Exported => $"{field}: {Show(change.New)}",
            AuditAction.Deleted when change.New is null => $"{field}: {Show(change.Old)}",
            _ => $"{field}: {Show(change.Old)} → {Show(change.New)}"
        };
    }

    /// <summary>Valor guardado (texto invariante) a texto para el auditor.</summary>
    private static string Display(string field, string value, IReadOnlyDictionary<Guid, string> names)
    {
        if ((EmployeeRefs.Contains(field) || NameRefs.Contains(field) || UserRefs.Contains(field)) && Guid.TryParse(value, out var id))
            return names.GetValueOrDefault(id, value);
        if (value == "true") return "Sí";
        if (value == "false") return "No";
        if (IsoDate().IsMatch(value) && DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (IsoDateTime().IsMatch(value) && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt.UtcDateTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + " UTC";
        return value;
    }

    private static async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(ApplicationDbContext db, Guid tenantId, IEnumerable<AuditChange> changes)
    {
        var list = changes.ToList();
        HashSet<Guid> Ids(HashSet<string> fields) => list.Where(c => fields.Contains(c.Field))
            .SelectMany(c => new[] { c.Old, c.New })
            .Select(v => Guid.TryParse(v, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty).ToHashSet();

        var employees = Ids(EmployeeRefs);
        var others = Ids(NameRefs);
        var users = Ids(UserRefs).Select(g => g.ToString()).ToList();
        var names = new Dictionary<Guid, string>();
        if (employees.Count == 0 && others.Count == 0 && users.Count == 0) return names;

        if (users.Count > 0)
            foreach (var u in await db.Users.Where(u => u.TenantId == tenantId && users.Contains(u.Id))
                         .Select(u => new { u.Id, Name = u.Email ?? u.UserName }).ToListAsync())
                if (Guid.TryParse(u.Id, out var g) && u.Name is not null) names[g] = u.Name;

        // Incluye registros dados de baja: la auditoría habla del pasado
        foreach (var e in await db.Employees.IgnoreQueryFilters().Where(e => e.TenantId == tenantId && employees.Contains(e.Id))
                     .Select(e => new { e.Id, e.EmployeeNumber, e.FirstName, e.LastName }).ToListAsync())
            names[e.Id] = $"{e.EmployeeNumber} {e.FirstName} {e.LastName}";
        if (others.Count > 0)
        {
            foreach (var p in await db.JobPositions.IgnoreQueryFilters().Where(p => p.TenantId == tenantId && others.Contains(p.Id))
                         .Select(p => new { p.Id, p.Title }).ToListAsync())
                names[p.Id] = p.Title;
            foreach (var u in await db.OrganizationUnits.IgnoreQueryFilters().Where(u => u.TenantId == tenantId && others.Contains(u.Id))
                         .Select(u => new { u.Id, u.Name }).ToListAsync())
                names[u.Id] = u.Name;
            foreach (var l in await db.WorkLocations.IgnoreQueryFilters().Where(l => l.TenantId == tenantId && others.Contains(l.Id))
                         .Select(l => new { l.Id, l.Name }).ToListAsync())
                names[l.Id] = l.Name;
            foreach (var r in await db.HumanFlowRoles.IgnoreQueryFilters().Where(r => r.TenantId == tenantId && others.Contains(r.Id))
                         .Select(r => new { r.Id, r.Name }).ToListAsync())
                names[r.Id] = r.Name;
        }
        return names;
    }

    private static IEnumerable<AuditChange> FilterChanges(AuditFilter f)
    {
        yield return new AuditChange("From", null, AuditInterceptor.Format(f.From));
        yield return new AuditChange("To", null, AuditInterceptor.Format(f.To));
        if (f.UserId is not null)     yield return new AuditChange("UserId", null, f.UserId);
        if (f.EmployeeId is not null) yield return new AuditChange("EmployeeId", null, f.EmployeeId.ToString());
        if (f.EntityType is not null) yield return new AuditChange("EntityType", null, AuditLabels.Entity(f.EntityType));
        if (f.Action is not null)     yield return new AuditChange("Action", null, AuditLabels.Action(f.Action.Value));
    }

    private static Task<string?> ActorNameAsync(ApplicationDbContext db)
        => db.ActorUserId is null ? Task.FromResult<string?>(null)
            : db.Users.AsNoTracking().Where(u => u.Id == db.ActorUserId).Select(u => u.Email ?? u.UserName).FirstOrDefaultAsync();

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}$")]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T")]
    private static partial Regex IsoDateTime();
}
