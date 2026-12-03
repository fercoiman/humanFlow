using System.Security.Claims;
using HumanFlow.Web.Diagnostics;

namespace HumanFlow.Tests.Diagnostics;

public sealed class LogScopeTests
{
    private static ClaimsPrincipal User(string id)
        => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "test"));

    private static Dictionary<string, object?> Fields(LogScopeState s) => s.ToDictionary(p => p.Key, p => p.Value);

    [Fact]
    public void includes_user_and_tenant()
    {
        var tenant = Guid.NewGuid();
        var scope = Fields(LogScope.For(User("u-1"), () => tenant));
        Assert.Equal("u-1", scope["UserId"]);
        Assert.Equal(tenant, scope["TenantId"]);
    }

    [Fact]
    public void tenant_assigned_after_scope_opened_is_logged()
    {
        // Blazor: el evento abre el scope y la página asigna el tenant recién durante el evento
        var tenant = Guid.Empty;
        var scope = LogScope.For(User("u-1"), () => tenant);
        tenant = Guid.NewGuid();
        Assert.Equal(tenant, Fields(scope)["TenantId"]);
    }

    [Fact]
    public void text_form_is_readable_in_plain_console_logs()
    {
        var tenant = Guid.Parse("11111111-2222-3333-4444-555555555555");
        Assert.Equal("UserId:u-1 TenantId:11111111-2222-3333-4444-555555555555",
                     LogScope.For(User("u-1"), () => tenant).ToString());
    }

    [Fact]
    public void anonymous_without_tenant_is_empty()
        => Assert.Empty(LogScope.For(new ClaimsPrincipal(new ClaimsIdentity()), () => Guid.Empty));

    [Fact]
    public void tenant_not_yet_resolved_is_omitted()
    {
        var scope = Fields(LogScope.For(User("u-1"), () => Guid.Empty));
        Assert.False(scope.ContainsKey("TenantId"));
        Assert.Equal("u-1", scope["UserId"]);
    }
}
