using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Recruitment;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Data;
using HumanFlow.Web.Security;
using Microsoft.AspNetCore.Components;

namespace HumanFlow.Web.Components.Pages.Recruitment.Tabs;

/// <summary>
/// Base de las pestañas del detalle de requisición. La página carga los datos y los pasa como parámetros;
/// cada pestaña guarda sus cambios y avisa con <see cref="OnChanged"/> para que la página recargue.
/// </summary>
public abstract class RequisitionTabBase : ComponentBase
{
    [Inject] protected ApplicationDbContext DbContext { get; set; } = default!;
    [Inject] protected CurrentUserService CurrentUser { get; set; } = default!;

    [Parameter, EditorRequired] public JobRequisition Requisition { get; set; } = default!;
    [Parameter] public List<Employee> Employees { get; set; } = [];
    [Parameter] public UserAccessInfo? Access { get; set; }
    [Parameter] public EventCallback OnChanged { get; set; }

    protected string? _permissionError;

    protected bool Can(string permission) => Access?.Can(permission) == true;

    /// <summary>Verificación del lado del servidor antes de cada acción (lee la base).</summary>
    protected async Task<bool> Authorize(string permission)
    {
        _permissionError = await CurrentUser.CanAsync(permission) ? null : "No tiene permisos para realizar esta acción.";
        return _permissionError is null;
    }

    protected Task ReloadAsync() => OnChanged.InvokeAsync();

    protected string GetEmployeeName(Guid? id) =>
        id is null ? "—" : (Employees.FirstOrDefault(e => e.Id == id)?.FullName ?? "—");

    protected static Guid? ToGuid(string? s) => Guid.TryParse(s, out var g) ? g : null;
}
