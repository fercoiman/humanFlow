using System.Security.Claims;
using HumanFlow.Domain.Security;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using HumanFlow.Web.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HumanFlow.ComponentTests;

/// <summary>
/// Contexto de bUnit con una base en memoria propia del test y un usuario autenticado real:
/// sus permisos salen de la base (rol → permisos) a través del mismo CurrentUserService que usa la app.
/// </summary>
public abstract class ComponentTestBase : BunitContext
{
    private readonly string _database = $"components-{Guid.NewGuid():N}";

    protected Guid TenantId { get; } = Guid.NewGuid();
    protected string UserId { get; } = Guid.NewGuid().ToString();
    protected Guid RoleId { get; } = Guid.NewGuid();

    protected ComponentTestBase()
    {
        Services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase(_database));
        Services.AddScoped<CurrentUserService>();

        var auth = AddAuthorization();
        auth.SetAuthorized("usuario.prueba");
        auth.SetClaims(new Claim(ClaimTypes.NameIdentifier, UserId));
    }

    /// <summary>Contexto aparte (sin filtro de tenant) para preparar datos y verificar lo guardado.</summary>
    protected ApplicationDbContext NewDb()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(_database).Options);
        db.DisableTenantFilter();
        return db;
    }

    /// <summary>Crea el tenant y el usuario con un rol que otorga exactamente estos permisos.</summary>
    protected void SignInWith(string countryCode, params string[] permissions)
    {
        using var db = NewDb();
        db.Tenants.Add(new Tenant { Id = TenantId, Name = "Empresa de prueba", Slug = "prueba", CountryCode = countryCode });
        db.Users.Add(new ApplicationUser { Id = UserId, UserName = "usuario.prueba", TenantId = TenantId });
        db.HumanFlowRoles.Add(new Role { Id = RoleId, TenantId = TenantId, Name = "Rol de prueba", Description = "Rol de prueba" });
        db.UserTenantRoles.Add(new UserTenantRole { UserId = UserId, RoleId = RoleId });
        db.RolePermissions.AddRange(permissions.Select(p => new RolePermission { RoleId = RoleId, PermissionKey = p }));
        db.SaveChanges();
    }

    /// <summary>Saca un permiso del rol, como si un administrador lo revocara con la pantalla abierta.</summary>
    protected void Revoke(string permission)
    {
        using var db = NewDb();
        db.RolePermissions.RemoveRange(db.RolePermissions.Where(p => p.RoleId == RoleId && p.PermissionKey == permission));
        db.SaveChanges();
    }

    /// <summary>Permisos del usuario como los resuelve la página (también fija el tenant del DbContext de la app).</summary>
    protected UserAccessInfo Access()
        => Services.GetRequiredService<CurrentUserService>().GetAccessAsync().GetAwaiter().GetResult()
           ?? throw new InvalidOperationException("El usuario de prueba no tiene acceso.");
}
