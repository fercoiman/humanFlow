using HumanFlow.Domain.Auditing;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Components.Pages.Audit;
using HumanFlow.Web.Data.Auditing;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace HumanFlow.ComponentTests;

/// <summary>Pantalla del auditor: lo más reciente primero, filtro por legajo y nada sin permiso.</summary>
public sealed class AuditLogTests : ComponentTestBase
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Luis = Guid.NewGuid();

    private void Seed()
    {
        using var db = NewDb();
        var now = DateTimeOffset.UtcNow;
        AuditEntry E(Guid employee, string summary, TimeSpan ago, string change) => new()
        {
            TenantId = TenantId, OccurredAt = now - ago, UserName = "operador@demo.test", Action = AuditAction.Updated,
            EntityType = "Employee", EntityId = employee.ToString(), EmployeeId = employee, Summary = summary,
            Changes = AuditChange.Serialize([new AuditChange("LastName", "Viejo", change)])
        };
        db.AuditEntries.AddRange(
            E(Ana, "EMP-1 Ana Paz", TimeSpan.FromHours(3), "Primero"),
            E(Ana, "EMP-1 Ana Paz", TimeSpan.FromHours(1), "Último"),
            E(Luis, "EMP-2 Luis Gil", TimeSpan.FromHours(2), "Luis"));
        db.SaveChanges();
    }

    private IReadOnlyList<string> RecordColumn(IRenderedComponent<AuditLog> cut)
        => cut.FindAll("tbody tr td.hf-audit-record").Select(td => td.TextContent.Trim())
              .Where(r => r.StartsWith("EMP-")).ToList(); // el alta del usuario de prueba también queda auditada

    [Fact]
    public void auditor_sees_entries_newest_first()
    {
        SignInWith("AR", Permissions.AuditRead);
        Seed();

        var cut = Render<AuditLog>();

        cut.WaitForAssertion(() => Assert.Equal(["EMP-1 Ana Paz", "EMP-2 Luis Gil", "EMP-1 Ana Paz"], RecordColumn(cut)));
        Assert.Contains("Apellido: Viejo → Último", cut.FindAll("tbody tr").First(r => r.TextContent.Contains("EMP-")).TextContent);
    }

    [Fact]
    public void employee_query_parameter_filters_the_list()
    {
        SignInWith("AR", Permissions.AuditRead);
        Seed();

        Services.GetRequiredService<NavigationManager>().NavigateTo($"audit?employee={Ana}");
        var cut = Render<AuditLog>();

        cut.WaitForAssertion(() => Assert.Equal(["EMP-1 Ana Paz", "EMP-1 Ana Paz"], RecordColumn(cut)));
    }

    [Fact]
    public void without_audit_read_the_page_shows_no_data()
    {
        SignInWith("AR", Permissions.EmployeesRead);
        Seed();

        var cut = Render<AuditLog>();

        cut.WaitForAssertion(() => Assert.Equal("No tiene permisos para realizar esta acción.", cut.Find(".hf-alert-error").TextContent.Trim()));
        Assert.Empty(cut.FindAll("tbody tr"));
    }
}
