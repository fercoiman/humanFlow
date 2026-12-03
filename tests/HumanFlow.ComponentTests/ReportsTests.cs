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

    private IRenderedComponent<Reports> RenderTab(string tab)
    {
        var cut = Render<Reports>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("button.nav-link")));
        OpenTab(cut, tab);
        return cut;
    }

    [Fact]
    public void absences_tab_lists_who_is_out_today()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();
        using (var db = NewDb())
        {
            var emp = db.Employees.Single(e => e.EmployeeNumber == "EMP-001");
            db.EmployeeLeaves.Add(new EmployeeLeave
            {
                TenantId = TenantId, EmployeeId = emp.Id, Type = LeaveType.Sickness,
                StartDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-1)
            });
            db.SaveChanges();
        }

        var cut = RenderTab("Ausentes");

        cut.WaitForAssertion(() => Assert.Equal(["EMP-001"], ActiveNumbers(cut)));
        Assert.Contains("Enfermedad", cut.Find("table.hf-table tbody tr").TextContent);
    }

    [Fact]
    public void vacation_tab_shows_balance()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();

        var cut = RenderTab("Vacaciones");

        // Ingreso 15/01/2024: 14 días corridos por ley, ninguno tomado
        cut.WaitForAssertion(() =>
        {
            var row = cut.FindAll("table.hf-table tbody tr").First(r => r.TextContent.Contains("EMP-001"));
            Assert.Equal(["14", "0", "14"], row.QuerySelectorAll("td.text-end").Select(td => td.TextContent.Trim()));
        });
    }

    [Fact]
    public void vacation_tab_explains_each_country_rule()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();

        var cut = RenderTab("Vacaciones");

        cut.WaitForAssertion(() => Assert.Contains("Uruguay (Ley 12.590)", cut.Markup));
        Assert.DoesNotContain("Corresponden según la ley de Argentina", cut.Markup);
    }

    [Fact]
    public void absenteeism_tab_renders_without_leaves()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();

        var cut = RenderTab("Ausentismo");

        cut.WaitForAssertion(() => Assert.Contains("Ausentismo de 12 meses", cut.Markup));
        Assert.Contains("0,0 %", cut.Find(".hf-kpi-value").TextContent);
    }

    [Fact]
    public void payroll_tab_shows_totals_by_currency()
    {
        SignInWith("AR", Permissions.ReportsRead, Permissions.CompensationRead);
        Seed();
        using (var db = NewDb())
        {
            var emp = db.Employees.Single(e => e.EmployeeNumber == "EMP-001");
            db.SalaryHistories.Add(new SalaryHistory
            {
                TenantId = TenantId, EmployeeId = emp.Id, EffectiveDate = new DateOnly(2024, 1, 15), Currency = Currency.ARS,
                LocalCurrency = Currency.ARS, GrossAmount = 1_500_000, GrossAmountLocal = 1_500_000, GrossAmountUSD = 1_500, ExchangeRate = 1_000
            });
            db.SaveChanges();
        }

        var cut = RenderTab("Nómina");

        cut.WaitForAssertion(() => Assert.Contains("USD 1.500", cut.Find(".hf-kpi-value").TextContent));
        Assert.Contains(cut.FindAll(".hf-kpi-card"), k => k.TextContent.Contains("$ 1.500.000"));
        Assert.Contains("Sin sueldo cargado", cut.FindAll("table.hf-table tbody tr").First(r => r.TextContent.Contains("EMP-002")).TextContent);
    }

    [Fact]
    public void compensation_tabs_hidden_without_compensation_read()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();

        var cut = Render<Reports>();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("button.nav-link")));
        Assert.DoesNotContain(cut.FindAll("button.nav-link"), b => b.TextContent.Trim() is "Nómina" or "Masa salarial" or "Aumentos" or "Sueldos por puesto");
    }

    [Fact]
    public void requisitions_tab_shows_time_to_hire()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();
        var today = DateOnly.FromDateTime(DateTime.Today);
        using (var db = NewDb())
        {
            var hired = new Employee { TenantId = TenantId, EmployeeNumber = "EMP-010", FirstName = "Nueva", LastName = "Ingresante", HireDate = today, Status = EmployeeStatus.Active };
            var req = new HumanFlow.Domain.Recruitment.JobRequisition { TenantId = TenantId, RequisitionNumber = "REQ-001", Title = "Analista", OpenDate = today.AddDays(-20), VacanciesCount = 1 };
            var cand = new HumanFlow.Domain.Recruitment.Candidate { TenantId = TenantId, FirstName = "Nueva", LastName = "Ingresante" };
            db.AddRange(hired, req, cand);
            db.JobApplications.Add(new HumanFlow.Domain.Recruitment.JobApplication
            {
                TenantId = TenantId, CandidateId = cand.Id, JobRequisitionId = req.Id, ApplicationDate = today.AddDays(-15),
                Status = HumanFlow.Domain.Recruitment.JobApplicationStatus.Hired, HiredEmployeeId = hired.Id
            });
            db.SaveChanges();
        }

        var cut = RenderTab("Búsquedas");

        cut.WaitForAssertion(() =>
        {
            var row = cut.FindAll("table.hf-table tbody tr").First(r => r.TextContent.Contains("EMP-010"));
            Assert.Contains("20", row.QuerySelectorAll("td").Last().TextContent);
        });
    }

    [Fact]
    public void performance_tab_lists_missing_reviews()
    {
        SignInWith("AR", Permissions.ReportsRead);
        Seed();

        var cut = RenderTab("Desempeño");

        cut.WaitForAssertion(() =>
        {
            var missing = cut.FindAll("table.hf-missing-reviews tbody tr td:first-child").Select(td => td.TextContent.Trim()).ToList();
            Assert.Equal(["EMP-001", "EMP-002"], missing);
        });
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
