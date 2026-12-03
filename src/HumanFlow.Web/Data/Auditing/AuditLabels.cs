using HumanFlow.Domain.Auditing;

namespace HumanFlow.Web.Data.Auditing;

/// <summary>Nombres en español para el auditor. Sin traducción se muestra el nombre técnico.</summary>
public static class AuditLabels
{
    private static readonly Dictionary<string, string> Entities = new()
    {
        ["Employee"] = "Legajo",
        ["SalaryHistory"] = "Sueldo",
        ["EmployeeLeave"] = "Licencia",
        ["TerminationRecord"] = "Desvinculación",
        ["PositionHistory"] = "Historial de puesto",
        ["EmployeeContact"] = "Contacto del legajo",
        ["EmployeeDocument"] = "Documento del legajo",
        ["EmployeeWorkplace"] = "Lugar de trabajo",
        ["EmployeeImportBatch"] = "Importación de legajos",
        ["PerformanceReview"] = "Evaluación de desempeño",
        ["JobPosition"] = "Puesto",
        ["OrganizationUnit"] = "Área",
        ["WorkLocation"] = "Sede",
        ["Holiday"] = "Feriado",
        ["TenantLaborSettings"] = "Convenio",
        ["Country"] = "País",
        ["City"] = "Ciudad",
        ["Locality"] = "Localidad",
        ["Contact"] = "Contacto",
        ["JobRequisition"] = "Búsqueda",
        ["Candidate"] = "Candidato",
        ["JobApplication"] = "Postulación",
        ["Interview"] = "Entrevista",
        ["ApplicationUser"] = "Usuario",
        ["Role"] = "Rol",
        ["RolePermission"] = "Permiso de rol",
        ["UserTenantRole"] = "Rol de usuario",
        ["PermissionDefinition"] = "Catálogo de permisos",
        ["Tenant"] = "Empresa",
        ["AuditEntry"] = "Auditoría",
    };

    private static readonly Dictionary<string, string> Fields = new()
    {
        ["EmployeeNumber"] = "Número de legajo",
        ["FirstName"] = "Nombre",
        ["LastName"] = "Apellido",
        ["Email"] = "Email",
        ["PersonalEmail"] = "Email personal",
        ["Phone"] = "Teléfono",
        ["PhoneNumber"] = "Teléfono",
        ["BirthDate"] = "Fecha de nacimiento",
        ["NationalId"] = "Documento",
        ["TaxId"] = "CUIL/CUIT",
        ["MaritalStatus"] = "Estado civil",
        ["Nationality"] = "Nacionalidad",
        ["AddressStreet"] = "Domicilio",
        ["Status"] = "Estado",
        ["HireDate"] = "Fecha de ingreso",
        ["TerminationDate"] = "Fecha de egreso",
        ["SeniorityDate"] = "Fecha de antigüedad",
        ["HasFamilyDependents"] = "Tiene familiares a cargo",
        ["OrganizationUnitId"] = "Área",
        ["JobPositionId"] = "Puesto",
        ["ManagerEmployeeId"] = "Jefe directo",
        ["EmployeeId"] = "Legajo",
        ["WorkLocationId"] = "Sede",
        ["HolidayLocationId"] = "Feriados de la sede",
        ["EffectiveDate"] = "Fecha de vigencia",
        ["GrossAmount"] = "Sueldo bruto",
        ["GrossAmountLocal"] = "Sueldo bruto (moneda local)",
        ["Currency"] = "Moneda",
        // Nombres anteriores a la moneda UYU (entradas viejas de auditoría)
        ["GrossAmountARS"] = "Sueldo bruto (ARS)",
        ["IsUSD"] = "En dólares",
        ["LocalCurrency"] = "Moneda local",
        ["GrossAmountUSD"] = "Sueldo bruto (USD)",
        
        ["ExchangeRate"] = "Tipo de cambio",
        ["ChangeReason"] = "Motivo",
        ["Notes"] = "Notas",
        ["Type"] = "Tipo",
        ["StartDate"] = "Desde",
        ["EndDate"] = "Hasta",
        ["ExpectedReturnDate"] = "Regreso previsto",
        ["ReturnDate"] = "Regreso",
        ["ComplianceNote"] = "Motivo de la excepción legal",
        ["ExitDate"] = "Fecha de egreso",
        ["ExitType"] = "Tipo de egreso",
        ["Reason"] = "Motivo",
        ["NoticeDate"] = "Fecha de preaviso",
        ["SeveranceTotalArs"] = "Indemnización total (ARS)",
        ["Name"] = "Nombre",
        ["Title"] = "Título",
        ["Description"] = "Descripción",
        ["Code"] = "Código",
        ["IsActive"] = "Activo",
        ["Date"] = "Fecha",
        ["IsDayOff"] = "No laborable",
        ["CountryCode"] = "País",
        ["StateName"] = "Provincia/estado",
        ["Mode"] = "Modalidad",
        ["PermissionKey"] = "Permiso",
        ["RoleId"] = "Rol",
        ["UserId"] = "Usuario",
        ["IsArchived"] = "Archivado",
        ["PlatformRole"] = "Rol de plataforma",
        ["DisplayName"] = "Nombre visible",
        ["PasswordHash"] = "Contraseña",
        ["SecurityStamp"] = "Sello de seguridad",
        ["LockoutEnd"] = "Bloqueado hasta",
        ["TwoFactorEnabled"] = "Doble factor",
        ["EmailConfirmed"] = "Email confirmado",
        ["UserName"] = "Usuario",
        ["WeeklyHours"] = "Horas semanales",
        // Filtros de una exportación
        ["From"] = "Desde",
        ["To"] = "Hasta",
        ["EntityType"] = "Tipo de dato",
        ["Action"] = "Acción",
    };

    public static string Entity(string type) => Entities.GetValueOrDefault(type, type);

    public static string Field(string field) => Fields.GetValueOrDefault(field, field);

    public static string Action(AuditAction action) => action switch
    {
        AuditAction.Created  => "Alta",
        AuditAction.Updated  => "Modificación",
        AuditAction.Deleted  => "Baja",
        AuditAction.Restored => "Reactivación",
        AuditAction.Exported => "Exportación",
        _ => action.ToString()
    };

    /// <summary>Tipos de dato para el filtro de la pantalla, ordenados por nombre en español.</summary>
    public static IReadOnlyList<(string Type, string Label)> EntityOptions { get; } =
        Entities.Where(e => e.Key != "AuditEntry").Select(e => (e.Key, e.Value)).OrderBy(e => e.Value).ToList();
}
