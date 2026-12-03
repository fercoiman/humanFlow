using System.Collections;
using System.Security.Claims;
using HumanFlow.Web.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace HumanFlow.Web.Diagnostics;

/// <summary>
/// Datos que se agregan a cada línea de log para saber de qué usuario y tenant viene:
/// así se puede filtrar el log por cliente al diagnosticar un problema.
/// </summary>
public static class LogScope
{
    /// <summary>El tenant se lee al escribir cada línea: en Blazor la página lo asigna durante el evento.</summary>
    public static LogScopeState For(ClaimsPrincipal user, Func<Guid> tenantId)
        => new(user.FindFirstValue(ClaimTypes.NameIdentifier), tenantId);

    /// <summary>Abre el scope solo si hay datos (un request anónimo no agrega nada al log).</summary>
    public static IDisposable? Begin(ILogger logger, ClaimsPrincipal user, Func<Guid> tenantId)
    {
        var scope = For(user, tenantId);
        return scope.Count == 0 ? null : logger.BeginScope(scope);
    }

    /// <summary>Scope de logging para cada request HTTP (usuario; el tenant se resuelve recién en el circuito).</summary>
    public static IApplicationBuilder UseRequestLogScope(this IApplicationBuilder app)
        => app.Use(async (context, next) =>
        {
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("HumanFlow.Request");
            using (Begin(logger, context.User, () => Guid.Empty))
                await next(context);
        });
}

/// <summary>
/// Propiedades del scope, evaluadas al escribir cada línea. El formateador JSON las emite como
/// campos; el de consola simple usa <see cref="ToString"/> ("UserId:… TenantId:…").
/// </summary>
public sealed class LogScopeState(string? userId, Func<Guid> tenantId) : IReadOnlyList<KeyValuePair<string, object?>>
{
    private List<KeyValuePair<string, object?>> Fields()
    {
        var fields = new List<KeyValuePair<string, object?>>(2);
        if (userId is not null) fields.Add(new("UserId", userId));
        if (tenantId() is var t && t != Guid.Empty) fields.Add(new("TenantId", t));
        return fields;
    }

    public int Count => Fields().Count;
    public KeyValuePair<string, object?> this[int index] => Fields()[index];
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => Fields().GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public override string ToString() => string.Join(" ", Fields().Select(p => $"{p.Key}:{p.Value}"));
}

/// <summary>
/// Blazor Server: cada evento de la pantalla (clic, navegación) se procesa en el circuito, fuera
/// del pipeline HTTP. Este handler abre el scope de logging con el usuario y el tenant que el
/// DbContext del circuito tenga asignado al momento de cada línea de log.
/// </summary>
public sealed class LogScopeCircuitHandler(
    AuthenticationStateProvider auth, ApplicationDbContext db, ILogger<LogScopeCircuitHandler> logger) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next)
        => async context =>
        {
            var state = await auth.GetAuthenticationStateAsync();
            using (LogScope.Begin(logger, state.User, () => db.TenantFilterId))
                await next(context);
        };
}
