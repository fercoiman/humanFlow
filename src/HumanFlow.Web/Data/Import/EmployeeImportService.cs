using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Employees.Import;
using HumanFlow.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data.Import;

public sealed record ImportOptions(ExistingRowMode Mode, bool CreateMissingMasterData);

public sealed record ImportResult(int Created, int Updated, int Skipped, int JobPositionsCreated, int OrganizationUnitsCreated);

/// <summary>Valida la planilla contra los datos del tenant y la aplica en una sola transacción.</summary>
public static class EmployeeImportService
{
    public static async Task<ImportPreview> PreviewAsync(ApplicationDbContext db, Guid tenantId, IReadOnlyList<ImportSourceRow> rows,
                                                         IReadOnlyDictionary<ImportField, int> mapping, ImportOptions options)
        => EmployeeImport.Validate(rows, mapping, await BuildContextAsync(db, tenantId, options));

    /// <summary>
    /// Vuelve a validar con los datos actuales y, si no hay errores, crea y actualiza todos los legajos o ninguno.
    /// Devuelve la vista previa usada; el resultado es null si había errores.
    /// </summary>
    public static async Task<(ImportPreview Preview, ImportResult? Result)> ApplyAsync(
        ApplicationDbContext db, Guid tenantId, IReadOnlyList<ImportSourceRow> rows, IReadOnlyDictionary<ImportField, int> mapping,
        ImportOptions options, string fileName, string? importedBy, Func<Task<string>>? nextEmployeeNumber = null)
    {
        var preview = await PreviewAsync(db, tenantId, rows, mapping, options);
        if (!preview.CanImport) return (preview, null);
        nextEmployeeNumber ??= () => EmployeeNumbers.NextAsync(db, tenantId);

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;

        // Datos maestros nuevos
        foreach (var title in preview.NewJobPositions)
            db.JobPositions.Add(new JobPosition { TenantId = tenantId, Title = title });
        foreach (var name in preview.NewOrganizationUnits)
            db.OrganizationUnits.Add(new OrganizationUnit { TenantId = tenantId, Name = name });
        await db.SaveChangesAsync();

        var positions = (await db.JobPositions.Where(p => p.TenantId == tenantId && !p.IsDeleted).ToListAsync())
            .GroupBy(p => EmployeeImport.Normalize(p.Title)).ToDictionary(g => g.Key, g => g.First().Id);
        var units = (await db.OrganizationUnits.Where(u => u.TenantId == tenantId && !u.IsDeleted).ToListAsync())
            .GroupBy(u => EmployeeImport.Normalize(u.Name)).ToDictionary(g => g.Key, g => g.First().Id);
        Guid? PositionId(string? name) => name is null ? null : positions.GetValueOrDefault(EmployeeImport.Normalize(name));
        Guid? UnitId(string? name) => name is null ? null : units.GetValueOrDefault(EmployeeImport.Normalize(name));

        var origin = $"Importación del archivo «{fileName}»";
        int created = 0, updated = 0, skipped = 0;
        foreach (var row in preview.Rows)
        {
            var v = row.Values;
            if (row.Action == ImportAction.Create)
            {
                var employee = new Employee
                {
                    TenantId = tenantId,
                    EmployeeNumber = await nextEmployeeNumber(),
                    FirstName = v.FirstName!, LastName = v.LastName!,
                    Email = v.Email, PersonalEmail = v.PersonalEmail, Phone = v.Phone,
                    NationalId = v.NationalId, TaxId = v.TaxId, BirthDate = v.BirthDate,
                    Nationality = v.Nationality, AddressStreet = v.AddressStreet,
                    HasFamilyDependents = v.HasFamilyDependents ?? false,
                    Status = v.Status ?? EmployeeStatus.Draft, HireDate = v.HireDate,
                    JobPositionId = PositionId(v.JobPosition), OrganizationUnitId = UnitId(v.OrganizationUnit)
                };
                db.Employees.Add(employee);
                db.EmployeeEvents.Add(new EmployeeEvent
                {
                    TenantId = tenantId, EmployeeId = employee.Id, EventType = EmployeeEventTypes.Created,
                    Title = "Alta del legajo por importación",
                    Description = $"{origin} (fila {row.RowNumber}). Estado inicial: {(employee.Status == EmployeeStatus.Active ? "Activo" : "Borrador")}"
                });
                if (employee.Status == EmployeeStatus.Active && employee.HireDate is DateOnly hire
                    && (employee.JobPositionId is not null || employee.OrganizationUnitId is not null))
                {
                    db.PositionHistories.Add(new PositionHistory
                    {
                        TenantId = tenantId, EmployeeId = employee.Id, StartDate = hire, Reason = PositionChangeReason.Hire,
                        JobPositionId = employee.JobPositionId, OrganizationUnitId = employee.OrganizationUnitId
                    });
                }
                created++;
            }
            else if (row.Action == ImportAction.Update)
            {
                var employee = await db.Employees.FirstAsync(e => e.Id == row.ExistingEmployeeId && e.TenantId == tenantId);
                var changes = ApplyChanges(employee, v);
                if (changes.Count == 0) { skipped++; continue; }
                employee.UpdatedAt = DateTimeOffset.UtcNow;
                db.EmployeeEvents.Add(new EmployeeEvent
                {
                    TenantId = tenantId, EmployeeId = employee.Id, EventType = EmployeeEventTypes.ImportUpdated,
                    Title = "Datos actualizados por importación",
                    Description = $"{origin} (fila {row.RowNumber}): {string.Join(", ", changes)}."
                });
                updated++;
            }
            else skipped++;
        }

        var result = new ImportResult(created, updated, skipped, preview.NewJobPositions.Count, preview.NewOrganizationUnits.Count);
        db.EmployeeImportBatches.Add(new EmployeeImportBatch
        {
            TenantId = tenantId, FileName = fileName, ImportedBy = importedBy, TotalRows = preview.Rows.Count,
            Created = created, Updated = updated, Skipped = skipped,
            JobPositionsCreated = result.JobPositionsCreated, OrganizationUnitsCreated = result.OrganizationUnitsCreated
        });
        await db.SaveChangesAsync();
        if (tx is not null) await tx.CommitAsync();
        return (preview, result);
    }

    /// <summary>Copia al legajo las celdas con datos que difieren; devuelve los nombres de los campos cambiados.</summary>
    private static List<string> ApplyChanges(Employee e, ImportedValues v)
    {
        var changes = new List<string>();
        void Set(string? value, string? current, Action<string> assign, string label)
        {
            if (value is null || value == current) return;
            assign(value);
            changes.Add(label);
        }
        Set(v.LastName, e.LastName, x => e.LastName = x, "apellido");
        Set(v.FirstName, e.FirstName, x => e.FirstName = x, "nombre");
        Set(v.Email, e.Email, x => e.Email = x, "email corporativo");
        Set(v.PersonalEmail, e.PersonalEmail, x => e.PersonalEmail = x, "email personal");
        Set(v.Phone, e.Phone, x => e.Phone = x, "teléfono");
        Set(v.NationalId, e.NationalId, x => e.NationalId = x, "DNI");
        Set(v.TaxId, e.TaxId, x => e.TaxId = x, "CUIL");
        Set(v.Nationality, e.Nationality, x => e.Nationality = x, "nacionalidad");
        Set(v.AddressStreet, e.AddressStreet, x => e.AddressStreet = x, "domicilio");
        if (v.BirthDate is DateOnly birth && birth != e.BirthDate) { e.BirthDate = birth; changes.Add("fecha de nacimiento"); }
        if (v.HasFamilyDependents is bool dep && dep != e.HasFamilyDependents) { e.HasFamilyDependents = dep; changes.Add("cargas de familia"); }
        return changes;
    }

    private static async Task<ImportContext> BuildContextAsync(ApplicationDbContext db, Guid tenantId, ImportOptions options)
        => new()
        {
            Employees = await db.Employees.Where(e => e.TenantId == tenantId && !e.IsDeleted)
                .Select(e => new ExistingEmployee(e.Id, e.EmployeeNumber, e.Email)).ToListAsync(),
            JobPositions = await db.JobPositions.Where(p => p.TenantId == tenantId && !p.IsDeleted).Select(p => p.Title).ToListAsync(),
            OrganizationUnits = await db.OrganizationUnits.Where(u => u.TenantId == tenantId && !u.IsDeleted).Select(u => u.Name).ToListAsync(),
            Mode = options.Mode,
            CreateMissingMasterData = options.CreateMissingMasterData,
            CountryCode = await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.CountryCode).FirstOrDefaultAsync(),
            Today = DateOnly.FromDateTime(DateTime.Today)
        };
}
