using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Employees.Import;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using HumanFlow.Web.Data.Import;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Import;

public sealed class EmployeeImportTests
{
    private static readonly DateOnly Today = new(2026, 11, 29);
    private static readonly string[] Headers =
        ["Legajo", "Apellido", "Nombre", "Email corporativo", "DNI", "CUIL", "Fecha de ingreso", "Estado", "Puesto", "Área", "Cargas de familia"];

    private static ImportSourceRow Row(int n, params string?[] cells) => new(n, cells);

    private static ImportPreview Validate(ImportContext ctx, params ImportSourceRow[] rows)
        => EmployeeImport.Validate(rows, EmployeeImport.AutoMap(Headers), ctx);

    private static ImportContext Ctx(ExistingRowMode mode = ExistingRowMode.Skip, bool createMissing = true) => new()
    {
        Today = Today, CountryCode = "AR", Mode = mode, CreateMissingMasterData = createMissing,
        Employees = [new ExistingEmployee(Guid.NewGuid(), "EMP-0001", "maria@demo.local")],
        JobPositions = ["Analista de RRHH"], OrganizationUnits = ["Recursos Humanos"]
    };

    [Fact]
    public void headers_are_matched_ignoring_case_accents_and_aliases()
    {
        var map = EmployeeImport.AutoMap(["APELLIDO", "nombre", "Mail", "Fecha Ingreso", "AREA", "cuit", "otra"]);
        Assert.Equal(0, map[ImportField.LastName]);
        Assert.Equal(2, map[ImportField.Email]);
        Assert.Equal(3, map[ImportField.HireDate]);
        Assert.Equal(4, map[ImportField.OrganizationUnit]);
        Assert.Equal(5, map[ImportField.TaxId]);
        Assert.False(map.ContainsValue(6));
    }

    [Fact]
    public void valid_new_row_is_created_with_normalized_values()
    {
        var p = Validate(Ctx(), Row(2, null, "Pérez", "Ana", "Ana.Perez@Empresa.com", "30.123.456", "27301234568", "01/02/2024", "", "analista de rrhh", "Recursos Humanos", "Sí"));
        var r = Assert.Single(p.Rows);
        Assert.Equal(ImportAction.Create, r.Action);
        Assert.Equal("ana.perez@empresa.com", r.Values.Email);
        Assert.Equal("30123456", r.Values.NationalId);
        Assert.Equal("27-30123456-8", r.Values.TaxId);
        Assert.Equal(new DateOnly(2024, 2, 1), r.Values.HireDate);
        Assert.Equal(EmployeeStatus.Active, r.Values.Status);
        Assert.True(r.Values.HasFamilyDependents);
        Assert.Empty(p.NewJobPositions);
        Assert.True(p.CanImport);
    }

    [Fact]
    public void row_matched_by_email_reports_the_existing_employee_number()
    {
        var p = Validate(Ctx(ExistingRowMode.Update), Row(2, null, null, null, "maria@demo.local", "28456789"));
        var r = Assert.Single(p.Rows);
        Assert.Equal(ImportAction.Update, r.Action);
        Assert.Null(r.Values.EmployeeNumber);
        Assert.Equal("EMP-0001", r.ExistingEmployeeNumber);
    }

    [Fact]
    public void unknown_employee_number_reports_only_that_error()
    {
        var p = Validate(Ctx(ExistingRowMode.Update), Row(2, "EMP-9999"));
        var r = Assert.Single(p.Rows);
        Assert.Equal(ImportAction.Error, r.Action);
        var error = Assert.Single(r.Errors);
        Assert.Contains("EMP-9999 no existe", error);
    }

    [Fact]
    public void invalid_cells_are_reported_per_row()
    {
        var p = Validate(Ctx(), Row(2, null, "", "Ana", "ana@", "12", "20-12345678-0", "31/02/2024", "Baja", null, null, "tal vez"));
        var r = Assert.Single(p.Rows);
        Assert.Equal(ImportAction.Error, r.Action);
        Assert.Contains(r.Errors, e => e.Contains("apellido"));
        Assert.Contains(r.Errors, e => e.Contains("Email corporativo inválido"));
        Assert.Contains(r.Errors, e => e.Contains("DNI inválido"));
        Assert.Contains(r.Errors, e => e.Contains("CUIL inválido"));
        Assert.Contains(r.Errors, e => e.Contains("Fecha de ingreso inválida"));
        Assert.Contains(r.Errors, e => e.Contains("Estado «Baja»"));
        Assert.Contains(r.Errors, e => e.Contains("Cargas de familia"));
        Assert.False(p.CanImport);
    }

    [Fact]
    public void active_status_requires_hire_date_and_empty_status_without_date_is_draft()
    {
        Assert.Contains(Validate(Ctx(), Row(2, null, "Pérez", "Ana", null, null, null, null, "Activo")).Rows[0].Errors, e => e.Contains("fecha de ingreso"));
        var draft = Validate(Ctx(), Row(2, null, "Pérez", "Ana")).Rows[0];
        Assert.Equal(ImportAction.Create, draft.Action);
        Assert.Equal(EmployeeStatus.Draft, draft.Values.Status);
    }

    [Fact]
    public void duplicates_inside_the_file_are_errors()
    {
        var p = Validate(Ctx(), Row(2, null, "Pérez", "Ana", "ana@empresa.com"), Row(3, null, "Gómez", "Luis", "ANA@empresa.com"));
        Assert.Equal(ImportAction.Create, p.Rows[0].Action);
        Assert.Contains(p.Rows[1].Errors, e => e.Contains("se repite en la fila 2"));
    }

    [Fact]
    public void existing_employee_is_skipped_or_updated_by_mode()
    {
        var byEmail = Row(2, null, "Gómez", "María", "MARIA@demo.local");
        Assert.Equal(ImportAction.Skip, Validate(Ctx(ExistingRowMode.Skip), byEmail).Rows[0].Action);
        Assert.Equal(ImportAction.Update, Validate(Ctx(ExistingRowMode.Update), byEmail).Rows[0].Action);
        var byNumber = Validate(Ctx(ExistingRowMode.Update), Row(2, "emp-0001", null, null, null, "28456789")).Rows[0];
        Assert.Equal(ImportAction.Update, byNumber.Action);
    }

    [Fact]
    public void unknown_employee_number_is_an_error()
        => Assert.Contains(Validate(Ctx(), Row(2, "EMP-0999", "Pérez", "Ana")).Rows[0].Errors, e => e.Contains("no existe"));

    [Fact]
    public void missing_master_data_is_created_or_rejected()
    {
        var row = Row(2, null, "Pérez", "Ana", null, null, null, "01/02/2024", null, "Contador", "Finanzas");
        var created = Validate(Ctx(createMissing: true), row);
        Assert.Equal(["Contador"], created.NewJobPositions);
        Assert.Equal(["Finanzas"], created.NewOrganizationUnits);
        Assert.True(created.CanImport);
        var rejected = Validate(Ctx(createMissing: false), row);
        Assert.Contains(rejected.Rows[0].Errors, e => e.Contains("«Contador» no existe"));
    }

    [Fact]
    public void blank_rows_are_ignored()
        => Assert.Single(Validate(Ctx(), Row(2, null, "Pérez", "Ana"), Row(3, "", " ", null)).Rows);

    [Theory]
    [InlineData("20123456786", true)]
    [InlineData("27301234568", true)]
    [InlineData("20123456780", false)]
    [InlineData("2012345678", false)]
    public void cuil_check_digit(string cuil, bool valid) => Assert.Equal(valid, EmployeeImport.IsValidCuil(cuil));

    [Fact]
    public void non_argentine_tenants_keep_ids_as_typed()
    {
        var ctx = Ctx() with { CountryCode = "UY" };
        var r = Validate(ctx, Row(2, null, "Pérez", "Ana", null, "1.234.567-8", "212345670018")).Rows[0];
        Assert.Equal(ImportAction.Create, r.Action);
        Assert.Equal("1.234.567-8", r.Values.NationalId);
    }

    // ── Archivos ─────────────────────────────────────────────────

    [Fact]
    public void csv_parser_handles_quotes_separators_and_line_breaks()
    {
        var rows = SpreadsheetReader.ParseCsv("Apellido;Nombre\r\n\"Pérez; Gómez\";\"Ana \"\"Anita\"\"\"\nLópez;Luis", ';');
        Assert.Equal(3, rows.Count);
        Assert.Equal("Pérez; Gómez", rows[1][0]);
        Assert.Equal("Ana \"Anita\"", rows[1][1]);
        Assert.Equal("Luis", rows[2][1]);
    }

    [Fact]
    public void csv_in_windows_1252_is_read()
    {
        var bytes = System.Text.Encoding.Latin1.GetBytes("Apellido,Nombre\nPeña,José\n");
        var data = SpreadsheetReader.Read(new MemoryStream(bytes), "lista.csv");
        Assert.Equal("Peña", data.Rows[0].Cells[0]);
        Assert.Equal(2, data.Rows[0].RowNumber);
    }

    [Fact]
    public void template_round_trips_and_its_example_row_is_valid()
    {
        var data = SpreadsheetReader.Read(new MemoryStream(SpreadsheetReader.BuildTemplate()), "plantilla.xlsx");
        var map = EmployeeImport.AutoMap(data.Headers.Select(h => h?.TrimEnd('*', ' ')).ToList());
        Assert.Equal(EmployeeImport.Fields.Count, map.Count);
        var preview = EmployeeImport.Validate(data.Rows, map, Ctx());
        var r = Assert.Single(preview.Rows);
        Assert.Empty(r.Errors);
        Assert.Equal(ImportAction.Create, r.Action);
    }

    // ── Aplicación ───────────────────────────────────────────────

    private static ApplicationDbContext NewDb()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        return db;
    }

    [Fact]
    public async Task apply_creates_employees_master_data_events_and_batch()
    {
        using var db = NewDb();
        var tenant = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = tenant, Name = "T", Slug = "t", CountryCode = "AR" });
        db.JobPositions.Add(new JobPosition { TenantId = tenant, Title = "Analista de RRHH" });
        db.Employees.Add(new Employee { TenantId = tenant, EmployeeNumber = "EMP-0001", FirstName = "María", LastName = "Gómez", Email = "maria@demo.local" });
        await db.SaveChangesAsync();

        var rows = new[]
        {
            Row(2, null, "Pérez", "Ana", "ana@empresa.com", null, null, "01/02/2024", null, "Analista de RRHH", "Finanzas"),
            Row(3, null, "Gómez", "María", "maria@demo.local", "28456789")
        };
        var n = 1;
        var (preview, result) = await EmployeeImportService.ApplyAsync(db, tenant, rows, EmployeeImport.AutoMap(Headers),
            new ImportOptions(ExistingRowMode.Update, CreateMissingMasterData: true), "lista.xlsx", "admin@test",
            () => Task.FromResult($"EMP-{++n:D4}"));

        Assert.NotNull(result);
        Assert.Equal(1, result.Created);
        Assert.Equal(1, result.Updated);
        Assert.Equal(1, result.OrganizationUnitsCreated);
        var ana = await db.Employees.SingleAsync(e => e.Email == "ana@empresa.com");
        Assert.Equal("EMP-0002", ana.EmployeeNumber);
        Assert.Equal(EmployeeStatus.Active, ana.Status);
        Assert.NotNull(ana.OrganizationUnitId);
        Assert.True(await db.PositionHistories.AnyAsync(p => p.EmployeeId == ana.Id));
        Assert.Equal("28456789", (await db.Employees.SingleAsync(e => e.EmployeeNumber == "EMP-0001")).NationalId);
        Assert.True(await db.EmployeeEvents.AnyAsync(e => e.EventType == EmployeeEventTypes.ImportUpdated));
        var batch = await db.EmployeeImportBatches.SingleAsync();
        Assert.Equal(("lista.xlsx", 1, 1), (batch.FileName, batch.Created, batch.Updated));
    }

    [Fact]
    public async Task apply_with_errors_changes_nothing()
    {
        using var db = NewDb();
        var tenant = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = tenant, Name = "T", Slug = "t", CountryCode = "AR" });
        await db.SaveChangesAsync();
        var rows = new[] { Row(2, null, "Pérez", "Ana", "ana@empresa.com"), Row(3, null, "", "Luis") };

        var (preview, result) = await EmployeeImportService.ApplyAsync(db, tenant, rows, EmployeeImport.AutoMap(Headers),
            new ImportOptions(ExistingRowMode.Skip, true), "lista.xlsx", null, () => Task.FromResult("EMP-0001"));

        Assert.Null(result);
        Assert.Equal(1, preview.Count(ImportAction.Error));
        Assert.Empty(await db.Employees.ToListAsync());
        Assert.Empty(await db.EmployeeImportBatches.ToListAsync());
    }
}
