namespace HumanFlow.Domain.Security;

public sealed record PermissionInfo(string Key, string Module, string DisplayName, bool IsManage);

/// <summary>Catálogo de permisos asignables a roles del tenant.</summary>
public static class Permissions
{
    public const string EmployeesRead      = "employees.read";
    public const string EmployeesManage    = "employees.manage";
    public const string LeavesManage       = "leaves.manage";
    public const string CompensationRead   = "compensation.read";
    public const string CompensationManage = "compensation.manage";
    public const string ReviewsManage      = "reviews.manage";
    public const string ContactsRead       = "contacts.read";
    public const string ContactsManage     = "contacts.manage";
    public const string RecruitmentRead    = "recruitment.read";
    public const string RecruitmentManage  = "recruitment.manage";
    public const string MasterDataRead     = "masterdata.read";
    public const string MasterDataManage   = "masterdata.manage";
    public const string AuditRead          = "audit.read";
    public const string ReportsRead        = "reports.read";

    public static readonly IReadOnlyList<PermissionInfo> All =
    [
        new(EmployeesRead,      "Legajos",        "Ver legajos",                         false),
        new(EmployeesManage,    "Legajos",        "Gestionar legajos (alta, edición, baja, reingreso)", true),
        new(LeavesManage,       "Legajos",        "Gestionar licencias",                 true),
        new(ReviewsManage,      "Legajos",        "Gestionar evaluaciones de desempeño", true),
        new(CompensationRead,   "Compensaciones", "Ver compensaciones y montos",         false),
        new(CompensationManage, "Compensaciones", "Gestionar compensaciones",            true),
        new(ContactsRead,       "Contactos",      "Ver contactos",                       false),
        new(ContactsManage,     "Contactos",      "Gestionar contactos",                 true),
        new(RecruitmentRead,    "Reclutamiento",  "Ver reclutamiento",                   false),
        new(RecruitmentManage,  "Reclutamiento",  "Gestionar reclutamiento",             true),
        new(MasterDataRead,     "Datos maestros", "Ver datos maestros",                  false),
        new(MasterDataManage,   "Datos maestros", "Gestionar datos maestros",            true),
        new(AuditRead,          "Auditoría",      "Ver auditoría (quién cambió qué y cuándo)", false),
        new(ReportsRead,        "Informes",       "Ver informes",                        false),
    ];

    /// <summary>Permiso de lectura que cada permiso de gestión implica.</summary>
    private static readonly Dictionary<string, string> ImpliedRead = new()
    {
        [EmployeesManage]    = EmployeesRead,
        [LeavesManage]       = EmployeesRead,
        [ReviewsManage]      = EmployeesRead,
        [CompensationManage] = CompensationRead,
        [ContactsManage]     = ContactsRead,
        [RecruitmentManage]  = RecruitmentRead,
        [MasterDataManage]   = MasterDataRead,
    };

    public static bool IsKnown(string key) => All.Any(p => p.Key == key);

    /// <summary>
    /// Evalúa un permiso. Los administradores (global o del tenant) tienen todos;
    /// un permiso de gestión implica el de lectura de su módulo.
    /// </summary>
    public static bool Has(UserActor actor, IReadOnlySet<string> granted, string key)
    {
        if (actor.IsGlobalAdmin || actor.IsTenantAdmin) return true;
        if (granted.Contains(key)) return true;
        return ImpliedRead.Any(kv => kv.Value == key && granted.Contains(kv.Key));
    }
}
