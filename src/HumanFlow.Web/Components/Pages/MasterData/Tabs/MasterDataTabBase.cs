using HumanFlow.Domain.Security;
using HumanFlow.Web.Data;
using HumanFlow.Web.Security;
using Microsoft.AspNetCore.Components;

namespace HumanFlow.Web.Components.Pages.MasterData.Tabs;

/// <summary>
/// Base de las pestañas de Datos maestros: cada una carga y edita su propio catálogo del tenant.
/// La página solo elige la pestaña visible, así que cada pestaña se monta (y recarga) al abrirla.
/// </summary>
public abstract class MasterDataTabBase : ComponentBase
{
    [Inject] protected ApplicationDbContext DbContext { get; set; } = default!;
    [Inject] protected CurrentUserService CurrentUser { get; set; } = default!;

    [Parameter, EditorRequired] public Guid TenantId { get; set; }
    [Parameter] public UserAccessInfo? Access { get; set; }

    protected string? _permissionError;
    protected readonly Dictionary<string, string> _errors = [];

    protected bool Can(string permission) => Access?.Can(permission) == true;

    /// <summary>Verificación del lado del servidor antes de cada acción (lee la base).</summary>
    protected async Task<bool> Authorize(string permission)
    {
        _permissionError = await CurrentUser.CanAsync(permission) ? null : "No tiene permisos para realizar esta acción.";
        return _permissionError is null;
    }

    protected bool HasError(string field) => _errors.ContainsKey(field);
    protected string ErrClass(string field) => HasError(field) ? "is-invalid" : "";
}
