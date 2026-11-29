using Microsoft.AspNetCore.Identity;
using HumanFlow.Domain.Security;

namespace HumanFlow.Web.Data;

// Add profile data for application users by adding properties to the ApplicationUser class
public class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }
    public PlatformRole PlatformRole { get; set; } = PlatformRole.None;

    /// <summary>Tenant al que pertenece el usuario (también los administradores globales).</summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// Tenant con el que trabaja un administrador global en las pantallas del día a día
    /// (legajos, contactos, reclutamiento, etc.). Null = su propio tenant. Se ignora para el resto.
    /// </summary>
    public Guid? WorkingTenantId { get; set; }

    /// <summary>Legajo vinculado (opcional, único por tenant).</summary>
    public Guid? EmployeeId { get; set; }

    /// <summary>Usuario archivado: no puede iniciar sesión y pierde las sesiones abiertas.</summary>
    public bool IsArchived { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }

    public bool IsGlobalAdmin => PlatformRole == PlatformRole.PlatformAdministrator;
}
