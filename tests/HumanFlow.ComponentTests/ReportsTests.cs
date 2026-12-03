using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Components.Pages.Reports;

namespace HumanFlow.ComponentTests;

/// <summary>Pantalla de informes: activos hoy y a otra fecha, gráficos y permiso.</summary>
public sealed class ReportsTests : ComponentTestBase
{
    private static readonly DateOnly ExitDay = new(2026, 6, 30);

    private void Seed()
    {
        using var db = NewDb();
        var sales = new OrganizationUnit { TenantId = TenantId, Name = "Ventas" };
        var finance = new OrganizationUnit { TenantId = TenantId, Name = "Finanzas" };
        db.OrganizationUnits.AddRange(sales, finance);
        Employee E(string number, OrganizationUnit unit, EmployeeStatus status = EmployeeStatus.Active) => new()
        {
            TenantId = TenantId, EmployeeNumber = number, FirstName = "Nombre", LastName = number,
            HireDate = new DateOnly(2024, 1, 15), Status = status, OrganizationUnitId = unit.Id
        };
        var gone = E("EMP-003", sales, EmployeeStatus.Terminated);
        db.Employees.AddRange(E("EMP-001", sales), E("EMP-002", finance), gone);
        db.TerminationRecords.Add(new TerminationRecord { TenantId = TenantId, EmployeeId = gone.Id, ExitDate = ExitDay, ExitType = ExitType.Voluntary });
        db.SaveChanges();
    }

    private static IReadOnlyList<string> ActiveNumbers(IRenderedComponent<Reports> cut)
        => cut.FindAll("table.hf-table tbody tr td:first-child").Select(td => td.TextContent.Trim()).ToList();

    private static void OpenTab(IRenderedComponent<Reports> cut, string name)
        => cut.FindAll("button.nav-link").First(b => b.TextContent.Trim() == name).Click();

    [Fact]
    public void active_tab_lists_active_employees_today()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();

        var cut = Render<Reports>();

        cut.WaitForAssertion(() => Assert.Equal(["EMP-001", "EMP-002"], ActiveNumbers(cut)));
    }

    [Fact]
    public void changing_cutoff_date_recomputes()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();
        var cut = Render<Reports>();
        cut.WaitForAssertion(() => Assert.Equal(2, ActiveNumbers(cut).Count));

        cut.Find("#rp-active-date").Change(ExitDay.ToString("yyyy-MM-dd"));

        cut.WaitForAssertion(() => Assert.Equal(["EMP-001", "EMP-002", "EMP-003"], ActiveNumbers(cut)));
    }

    [Fact]
    public void by_area_tab_draws_bars()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();
        var cut = Render<Reports>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("button.nav-link")));

        OpenTab(cut, "Por sede y área");

        cut.WaitForAssertion(() => Assert.Contains("Ventas: 1", cut.FindAll("title").Select(t => t.TextContent)));
        Assert.Contains("Finanzas: 1", cut.FindAll("title").Select(t => t.TextContent));
    }

    [Fact]
    public void turnover_ends_at_the_last_closed_month()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();
        var cut = Render<Reports>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("button.nav-link")));

        OpenTab(cut, "Rotación");

        var lastClosed = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
        var label = lastClosed.ToString("MMM yy", System.Globalization.CultureInfo.GetCultureInfo("es-AR"));
        cut.WaitForAssertion(() => Assert.Equal(label, cut.FindAll("table.hf-table tbody tr").Last().QuerySelector("td")!.TextContent.Trim()));
        Assert.Equal(12, cut.FindAll("table.hf-table tbody tr").Count);
    }

    [Fact]
    public void without_reports_read_nothing_is_shown()
    {
        SignInWith("AR", Permissions.EmployeesRead);
        Seed();

        var cut = Render<Reports>();

        cut.WaitForAssertion(() => Assert.Equal("No tiene permisos para realizar esta acción.", cut.Find(".hf-alert-error").TextContent.Trim()));
        Assert.Empty(cut.FindAll("table"));
    }
}
