using HumanFlow.Domain.Employees;
using HumanFlow.Web.Data;
using HumanFlow.Web.Security;
using Microsoft.AspNetCore.Components;

namespace HumanFlow.Web.Components.Pages.Employees.Tabs;

/// <summary>
/// Base de cada pestaña del legajo: recibe el empleado y los permisos del usuario, y avisa a la
/// página (<see cref="OnChanged"/>) cuando guardó algo para que recargue los datos compartidos.
/// </summary>
public abstract class EmployeeTabBase : ComponentBase
{
    protected const string NoPermission = "No tiene permisos para realizar esta acción.";

    [Inject] protected ApplicationDbContext DbContext { get; set; } = default!;
    [Inject] protected CurrentUserService CurrentUser { get; set; } = default!;

    [Parameter, EditorRequired] public Employee Employee { get; set; } = default!;
    [Parameter] public UserAccessInfo? Access { get; set; }
    [Parameter] public EventCallback OnChanged { get; set; }

    /// <summary>Para mostrar u ocultar acciones (permisos leídos al cargar la página).</summary>
    protected bool Can(string permission) => Access?.Can(permission) == true;

    /// <summary>Verificación del lado del servidor antes de cada acción (lee la base).</summary>
    protected Task<bool> AllowedAsync(string permission) => CurrentUser.CanAsync(permission);

    protected Task ReloadAsync() => OnChanged.InvokeAsync();

    /// <summary>Agrega un evento al historial del legajo (se guarda con el próximo SaveChanges).</summary>
    protected void AddEvent(string type, string title, string? description, DateTimeOffset occurredAt)
        => DbContext.EmployeeEvents.Add(new EmployeeEvent
        {
            TenantId    = Employee.TenantId,
            EmployeeId  = Employee.Id,
            EventType   = type,
            Title       = title,
            Description = description,
            OccurredAt  = occurredAt
        });

    /// <summary>Valor de un &lt;select&gt; con Guid (vacío = ninguno).</summary>
    protected static Guid? ToGuid(string? s) => Guid.TryParse(s, out var g) ? g : null;
}
