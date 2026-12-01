using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HumanFlow.Domain.Employees.Import;

/// <summary>Datos del legajo que se pueden importar desde una planilla.</summary>
public enum ImportField
{
    EmployeeNumber, LastName, FirstName, Email, PersonalEmail, Phone, NationalId, TaxId,
    BirthDate, HireDate, Status, JobPosition, OrganizationUnit, Nationality, AddressStreet, HasFamilyDependents
}

public sealed record ImportFieldInfo(ImportField Field, string Header, bool Required, string Help, params string[] Aliases);

public enum ExistingRowMode
{
    /// <summary>Las filas de legajos existentes no se modifican.</summary>
    Skip,
    /// <summary>Las celdas con datos reemplazan los del legajo existente.</summary>
    Update
}

public enum ImportAction { Create, Update, Skip, Error }

/// <summary>Fila leída de la planilla: número de fila (como lo ve el usuario) y celdas como texto.</summary>
public sealed record ImportSourceRow(int RowNumber, IReadOnlyList<string?> Cells);

public sealed record ExistingEmployee(Guid Id, string EmployeeNumber, string? Email);

public sealed record ImportContext
{
    public IReadOnlyList<ExistingEmployee> Employees { get; init; } = [];
    public IReadOnlyCollection<string> JobPositions { get; init; } = [];
    public IReadOnlyCollection<string> OrganizationUnits { get; init; } = [];
    public ExistingRowMode Mode { get; init; } = ExistingRowMode.Skip;
    /// <summary>Crear al importar los puestos y áreas que no existen en Datos maestros.</summary>
    public bool CreateMissingMasterData { get; init; } = true;
    /// <summary>País del tenant: con "AR" se validan DNI y CUIL argentinos.</summary>
    public string? CountryCode { get; init; }
    public required DateOnly Today { get; init; }
}

/// <summary>Valores ya interpretados de una fila. Null = la celda estaba vacía o la columna no se importa.</summary>
public sealed record ImportedValues
{
    public string? EmployeeNumber { get; init; }
    public string? LastName { get; init; }
    public string? FirstName { get; init; }
    public string? Email { get; init; }
    public string? PersonalEmail { get; init; }
    public string? Phone { get; init; }
    public string? NationalId { get; init; }
    public string? TaxId { get; init; }
    public DateOnly? BirthDate { get; init; }
    public DateOnly? HireDate { get; init; }
    public EmployeeStatus? Status { get; init; }
    public string? JobPosition { get; init; }
    public string? OrganizationUnit { get; init; }
    public string? Nationality { get; init; }
    public string? AddressStreet { get; init; }
    public bool? HasFamilyDependents { get; init; }
}

public sealed record ImportRowResult(int RowNumber, ImportAction Action, ImportedValues Values, Guid? ExistingEmployeeId,
                                     IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings,
                                     string? ExistingEmployeeNumber = null);

public sealed record ImportPreview(IReadOnlyList<ImportRowResult> Rows,
                                   IReadOnlyList<string> NewJobPositions, IReadOnlyList<string> NewOrganizationUnits)
{
    public int Count(ImportAction action) => Rows.Count(r => r.Action == action);
    public bool CanImport => Rows.Count > 0 && Count(ImportAction.Error) == 0 && Rows.Any(r => r.Action is ImportAction.Create or ImportAction.Update);
}

/// <summary>Interpreta y valida la planilla de importación de legajos. No accede a la base.</summary>
public static class EmployeeImport
{
    public const int MaxRows = 2000;

    public static readonly IReadOnlyList<ImportFieldInfo> Fields =
    [
        new(ImportField.EmployeeNumber,   "Legajo",             false, "Solo para actualizar legajos existentes (ej. EMP-0001). Vacío en las altas: el número se asigna solo.", "nro legajo", "numero de legajo", "n° legajo", "legajo n°"),
        new(ImportField.LastName,         "Apellido",           true,  "Obligatorio en las altas.", "apellidos", "last name", "surname"),
        new(ImportField.FirstName,        "Nombre",             true,  "Obligatorio en las altas.", "nombres", "first name"),
        new(ImportField.Email,            "Email corporativo",  false, "Único por empresa; se usa para identificar legajos existentes.", "email", "mail", "correo", "correo corporativo", "email laboral"),
        new(ImportField.PersonalEmail,    "Email personal",     false, "", "mail personal", "correo personal"),
        new(ImportField.Phone,            "Teléfono",           false, "", "telefono", "celular", "tel", "movil"),
        new(ImportField.NationalId,       "DNI",                false, "Solo números (también se aceptan puntos).", "documento", "nro documento", "numero de documento", "dni / documento"),
        new(ImportField.TaxId,            "CUIL",               false, "11 dígitos, con o sin guiones (ej. 20-12345678-9).", "cuil / cuit", "cuit", "cuil/cuit"),
        new(ImportField.BirthDate,        "Fecha de nacimiento",false, "dd/mm/aaaa.", "nacimiento", "fecha nacimiento", "fec. nacimiento"),
        new(ImportField.HireDate,         "Fecha de ingreso",   false, "dd/mm/aaaa. Obligatoria para legajos activos.", "ingreso", "fecha ingreso", "fecha de alta", "alta"),
        new(ImportField.Status,           "Estado",             false, "Activo o Borrador. Vacío = Activo si tiene fecha de ingreso.", "situacion"),
        new(ImportField.JobPosition,      "Puesto",             false, "Nombre del puesto en Datos maestros.", "cargo", "posicion"),
        new(ImportField.OrganizationUnit, "Área",               false, "Nombre del área (sector) en Datos maestros.", "area", "sector", "departamento", "gerencia"),
        new(ImportField.Nationality,      "Nacionalidad",       false, "", "pais de origen"),
        new(ImportField.AddressStreet,    "Domicilio",          false, "Calle y número.", "direccion", "calle", "domicilio calle"),
        new(ImportField.HasFamilyDependents, "Cargas de familia", false, "Sí o No.", "cargas familiares", "tiene cargas de familia"),
    ];

    public static ImportFieldInfo Info(ImportField field) => Fields.First(f => f.Field == field);

    /// <summary>Asocia cada dato con la columna de la planilla cuyo encabezado coincide (sin distinguir mayúsculas ni acentos).</summary>
    public static Dictionary<ImportField, int> AutoMap(IReadOnlyList<string?> headers)
    {
        var map = new Dictionary<ImportField, int>();
        var normalized = headers.Select(h => Normalize(h)).ToList();
        foreach (var f in Fields)
        {
            var candidates = f.Aliases.Prepend(f.Header).Select(Normalize).ToHashSet();
            var index = normalized.FindIndex(h => h.Length > 0 && candidates.Contains(h));
            if (index >= 0 && !map.ContainsValue(index)) map[f.Field] = index;
        }
        return map;
    }

    public static ImportPreview Validate(IReadOnlyList<ImportSourceRow> rows, IReadOnlyDictionary<ImportField, int> mapping, ImportContext ctx)
    {
        var argentina = string.Equals(ctx.CountryCode, "AR", StringComparison.OrdinalIgnoreCase);
        var byNumber = ctx.Employees.ToDictionary(e => e.EmployeeNumber.Trim().ToUpperInvariant());
        var byEmail = ctx.Employees.Where(e => !string.IsNullOrWhiteSpace(e.Email))
                                   .GroupBy(e => e.Email!.Trim().ToLowerInvariant())
                                   .ToDictionary(g => g.Key, g => g.First());
        var positions = ctx.JobPositions.Select(Normalize).ToHashSet();
        var units = ctx.OrganizationUnits.Select(Normalize).ToHashSet();
        var newPositions = new Dictionary<string, string>();
        var newUnits = new Dictionary<string, string>();
        var seenEmails = new Dictionary<string, int>();
        var seenNumbers = new Dictionary<string, int>();
        var results = new List<ImportRowResult>();

        foreach (var row in rows)
        {
            string? Cell(ImportField f)
            {
                if (!mapping.TryGetValue(f, out var i) || i < 0 || i >= row.Cells.Count) return null;
                var v = row.Cells[i]?.Trim();
                return string.IsNullOrEmpty(v) ? null : v;
            }
            if (Fields.All(f => Cell(f.Field) is null)) continue; // fila vacía

            var errors = new List<string>();
            var warnings = new List<string>();

            var number = Cell(ImportField.EmployeeNumber)?.ToUpperInvariant();
            var email = Cell(ImportField.Email)?.ToLowerInvariant();
            var personalEmail = Cell(ImportField.PersonalEmail)?.ToLowerInvariant();
            if (email is not null && !IsEmail(email)) errors.Add($"Email corporativo inválido: «{email}».");
            if (personalEmail is not null && !IsEmail(personalEmail)) errors.Add($"Email personal inválido: «{personalEmail}».");

            var birth = ParseDate(Cell(ImportField.BirthDate), "Fecha de nacimiento", errors);
            var hire = ParseDate(Cell(ImportField.HireDate), "Fecha de ingreso", errors);
            var status = ParseStatus(Cell(ImportField.Status), errors);
            var dependents = ParseBool(Cell(ImportField.HasFamilyDependents), "Cargas de familia", errors);
            var nationalId = ParseNationalId(Cell(ImportField.NationalId), argentina, errors);
            var taxId = ParseTaxId(Cell(ImportField.TaxId), argentina, errors);

            if (birth is DateOnly b && b > ctx.Today) errors.Add("La fecha de nacimiento no puede ser futura.");
            if (birth is DateOnly b2 && hire is DateOnly h && h < b2.AddYears(16))
                warnings.Add("Ingresó antes de los 16 años: verifique las fechas (edad mínima para trabajar, Ley 26.390).");
            if (hire is DateOnly h2 && h2 > ctx.Today) warnings.Add("La fecha de ingreso es futura.");

            // Duplicados dentro del archivo
            if (email is not null)
            {
                if (seenEmails.TryGetValue(email, out var first)) errors.Add($"El email corporativo se repite en la fila {first}.");
                else seenEmails[email] = row.RowNumber;
            }
            if (number is not null)
            {
                if (seenNumbers.TryGetValue(number, out var first)) errors.Add($"El legajo se repite en la fila {first}.");
                else seenNumbers[number] = row.RowNumber;
            }

            // Legajo existente: por número y, si no hay número, por email corporativo
            ExistingEmployee? existing = null;
            var unknownNumber = false;
            if (number is not null)
            {
                if (!byNumber.TryGetValue(number, out existing))
                {
                    unknownNumber = true;
                    errors.Add($"El legajo {number} no existe. Para dar de alta deje la columna Legajo vacía: el número se asigna automáticamente.");
                }
                else if (email is not null && byEmail.TryGetValue(email, out var other) && other.Id != existing.Id)
                    errors.Add($"El email corporativo ya pertenece al legajo {other.EmployeeNumber}.");
            }
            else if (email is not null)
                byEmail.TryGetValue(email, out existing);

            var values = new ImportedValues
            {
                EmployeeNumber = number, LastName = Cell(ImportField.LastName), FirstName = Cell(ImportField.FirstName),
                Email = email, PersonalEmail = personalEmail, Phone = Cell(ImportField.Phone),
                NationalId = nationalId, TaxId = taxId, BirthDate = birth, HireDate = hire, Status = status,
                JobPosition = Cell(ImportField.JobPosition), OrganizationUnit = Cell(ImportField.OrganizationUnit),
                Nationality = Cell(ImportField.Nationality), AddressStreet = Cell(ImportField.AddressStreet),
                HasFamilyDependents = dependents
            };

            ImportAction action;
            if (existing is not null)
            {
                action = ctx.Mode == ExistingRowMode.Update ? ImportAction.Update : ImportAction.Skip;
                if (action == ImportAction.Skip)
                    warnings.Add($"Ya existe el legajo {existing.EmployeeNumber}: se omite.");
                else if (values.HireDate is not null || values.Status is not null || values.JobPosition is not null || values.OrganizationUnit is not null)
                    warnings.Add("En los legajos existentes no se modifican estado, fecha de ingreso, puesto ni área: use el legajo para esos cambios.");
            }
            else if (unknownNumber)
                action = ImportAction.Error; // no es un alta: no se suman errores de campos obligatorios
            else
            {
                action = ImportAction.Create;
                if (values.LastName is null) errors.Add("El apellido es obligatorio.");
                if (values.FirstName is null) errors.Add("El nombre es obligatorio.");
                var effective = status ?? (hire is not null ? EmployeeStatus.Active : EmployeeStatus.Draft);
                if (effective == EmployeeStatus.Active && hire is null) errors.Add("La fecha de ingreso es obligatoria para legajos activos.");
                values = values with { Status = effective };
                CheckMasterData(values.JobPosition, "puesto", positions, newPositions, ctx.CreateMissingMasterData, errors);
                CheckMasterData(values.OrganizationUnit, "área", units, newUnits, ctx.CreateMissingMasterData, errors);
            }

            if (errors.Count > 0) action = ImportAction.Error;
            results.Add(new ImportRowResult(row.RowNumber, action, values, existing?.Id, errors, warnings, existing?.EmployeeNumber));
        }

        return new ImportPreview(results, newPositions.Values.Order().ToList(), newUnits.Values.Order().ToList());
    }

    private static void CheckMasterData(string? name, string label, HashSet<string> known, Dictionary<string, string> created,
                                        bool createMissing, List<string> errors)
    {
        if (name is null) return;
        var key = Normalize(name);
        if (known.Contains(key)) return;
        if (createMissing) created.TryAdd(key, name.Trim());
        else errors.Add($"El {label} «{name}» no existe en Datos maestros.");
    }

    // ── Interpretación de celdas ─────────────────────────────────

    private static readonly string[] DateFormats = ["dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "yyyy-MM-dd", "dd.MM.yyyy", "d/M/yy", "dd/MM/yy"];

    public static DateOnly? ParseDate(string? value, string label, List<string> errors)
    {
        if (value is null) return null;
        var text = value.Trim();
        // ClosedXML entrega las celdas de fecha como "yyyy-MM-dd" o con hora
        if (text.Length > 10 && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return DateOnly.FromDateTime(dt);
        if (DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;
        errors.Add($"{label} inválida: «{value}». Use dd/mm/aaaa.");
        return null;
    }

    public static EmployeeStatus? ParseStatus(string? value, List<string> errors)
    {
        if (value is null) return null;
        switch (Normalize(value))
        {
            case "activo": case "activa": case "active": return EmployeeStatus.Active;
            case "borrador": case "draft": return EmployeeStatus.Draft;
            default:
                errors.Add($"Estado «{value}» no admitido: solo se importan legajos Activos o en Borrador.");
                return null;
        }
    }

    public static bool? ParseBool(string? value, string label, List<string> errors)
    {
        if (value is null) return null;
        switch (Normalize(value))
        {
            case "si": case "s": case "x": case "1": case "true": case "verdadero": case "yes": return true;
            case "no": case "n": case "0": case "false": case "falso": return false;
            default:
                errors.Add($"{label}: «{value}» no es Sí ni No.");
                return null;
        }
    }

    public static string? ParseNationalId(string? value, bool argentina, List<string> errors)
    {
        if (value is null) return null;
        if (!argentina) return value.Trim();
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length is < 7 or > 8 || value.Any(c => !char.IsDigit(c) && c is not '.' and not ' '))
        {
            errors.Add($"DNI inválido: «{value}» (7 u 8 dígitos).");
            return null;
        }
        return digits;
    }

    public static string? ParseTaxId(string? value, bool argentina, List<string> errors)
    {
        if (value is null) return null;
        if (!argentina) return value.Trim();
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length != 11 || value.Any(c => !char.IsDigit(c) && c is not '-' and not ' ' and not '.') || !IsValidCuil(digits))
        {
            errors.Add($"CUIL inválido: «{value}» (11 dígitos con dígito verificador correcto).");
            return null;
        }
        return $"{digits[..2]}-{digits[2..10]}-{digits[10]}";
    }

    /// <summary>Dígito verificador del CUIL/CUIT (módulo 11).</summary>
    public static bool IsValidCuil(string digits)
    {
        if (digits.Length != 11 || !digits.All(char.IsDigit)) return false;
        int[] weights = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
        var sum = weights.Select((w, i) => w * (digits[i] - '0')).Sum();
        var check = 11 - sum % 11;
        if (check == 11) check = 0;
        return check != 10 && check == digits[10] - '0';
    }

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$", RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
    public static bool IsEmail(string value) => EmailPattern.IsMatch(value);

    /// <summary>Minúsculas, sin acentos ni espacios repetidos: para comparar encabezados y nombres.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ");
    }
}
