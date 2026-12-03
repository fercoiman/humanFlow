using AngleSharp.Dom;
using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Components.Pages.Employees.Tabs;
using HumanFlow.Web.Data;

namespace HumanFlow.ComponentTests;

/// <summary>
/// Pestaña Licencias: la ley laboral del país del tenant solo advierte. Una licencia que no cumple la LCT
/// no se guarda de una; "Registrar igual" exige un motivo y queda anotada como excepción.
/// </summary>
public sealed class EmployeeLeavesTabTests : ComponentTestBase
{
    private const string MondayWarning = "Las vacaciones deben comenzar un lunes";

    private int _changes;

    /// <summary>Un miércoles futuro: las vacaciones que empiezan ese día violan el art. 151.</summary>
    private static DateOnly NextWednesday()
    {
        var day = DateOnly.FromDateTime(DateTime.Today).AddDays(30);
        while (day.DayOfWeek != DayOfWeek.Wednesday) day = day.AddDays(1);
        return day;
    }

    private IRenderedComponent<EmployeeLeavesTab> RenderFor(string country, EmployeeLeave? existing = null)
    {
        SignInWith(country, Permissions.EmployeesRead, Permissions.LeavesManage);
        var employee = new Employee
        {
            TenantId = TenantId, EmployeeNumber = "EMP-0001", FirstName = "Ana", LastName = "Prueba",
            Status = existing is null ? EmployeeStatus.Active : EmployeeStatus.OnLeave,
            HireDate = DateOnly.FromDateTime(DateTime.Today).AddYears(-3)
        };
        using (var db = NewDb())
        {
            db.Employees.Add(employee);
            if (existing is not null)
            {
                existing.TenantId = TenantId;
                existing.EmployeeId = employee.Id;
                db.EmployeeLeaves.Add(existing);
            }
            db.SaveChanges();
        }
        List<EmployeeLeave> leaves = existing is null ? [] : [existing];

        EmployeeCalendar calendar;
        using (var db = NewDb()) calendar = WorkplaceCalendar.LoadAsync(db, TenantId, employee.Id).GetAwaiter().GetResult();

        var access = Access();
        return Render<EmployeeLeavesTab>(p => p
            .Add(x => x.Employee, employee)
            .Add(x => x.Leaves, leaves)
            .Add(x => x.Access, access)
            .Add(x => x.Calendar, calendar)
            .Add(x => x.EmploymentStart, employee.HireDate)
            .Add(x => x.OnChanged, () => _changes++));
    }

    private static void FillVacation(IRenderedComponent<EmployeeLeavesTab> cut, DateOnly start)
    {
        // Cada cambio vuelve a renderizar: hay que buscar el campo de nuevo antes de usarlo
        cut.Find("select").Change(nameof(LeaveType.Vacation));
        cut.FindAll("input[type=date]")[0].Change(start.ToString("yyyy-MM-dd"));
        cut.FindAll("input[type=date]")[1].Change(start.AddDays(14).ToString("yyyy-MM-dd"));
    }

    private static IElement Button(IRenderedComponent<EmployeeLeavesTab> cut, string text)
        => cut.FindAll("button").First(b => b.TextContent.Trim() == text);

    private List<EmployeeLeave> SavedLeaves()
    {
        using var db = NewDb();
        return db.EmployeeLeaves.ToList();
    }

    [Fact]
    public void a_leave_that_breaks_the_law_shows_warnings_and_is_not_saved()
    {
        var cut = RenderFor("AR");
        FillVacation(cut, NextWednesday());

        Button(cut, "Programar licencia").Click();

        cut.WaitForAssertion(() => Assert.Contains(MondayWarning, cut.Find(".hf-alert-warning").TextContent));
        Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Registrar igual");
        Assert.Empty(SavedLeaves());
        Assert.Equal(0, _changes);
    }

    [Fact]
    public void registering_anyway_requires_a_reason()
    {
        var cut = RenderFor("AR");
        FillVacation(cut, NextWednesday());
        Button(cut, "Programar licencia").Click();

        Button(cut, "Registrar igual").Click();

        cut.WaitForAssertion(() => Assert.Equal(
            "Indique el motivo para registrar la licencia a pesar de las advertencias.",
            cut.Find(".hf-alert-error").TextContent.Trim()));
        Assert.Empty(SavedLeaves());
    }

    [Fact]
    public void with_a_reason_it_is_saved_as_a_legal_exception()
    {
        var cut = RenderFor("AR");
        var start = NextWednesday();
        FillVacation(cut, start);
        Button(cut, "Programar licencia").Click();

        cut.Find(".hf-alert-warning input").Input("Acuerdo de partes por cierre de planta");
        Button(cut, "Registrar igual").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, _changes));
        var leave = Assert.Single(SavedLeaves());
        Assert.Equal((LeaveType.Vacation, start), (leave.Type, leave.StartDate));
        Assert.Contains("Acuerdo de partes por cierre de planta", leave.ComplianceNote);
        Assert.Contains(MondayWarning, leave.ComplianceNote);
        Assert.Empty(cut.FindAll(".hf-alert-warning"));
    }

    [Fact]
    public void a_leave_in_progress_shows_calendar_and_business_days_so_far()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = today.AddDays(-10);
        var cut = RenderFor("UY", new EmployeeLeave { Type = LeaveType.Sickness, StartDate = start });

        var businessDays = ArgentinaLct.CountWorkingDays(start, today, ArgentinaLct.NoHolidays);
        Assert.Contains($"10 días corridos · {businessDays} días hábiles (en curso)", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void without_leave_rules_for_the_country_the_leave_is_saved_directly()
    {
        var cut = RenderFor("PA");
        FillVacation(cut, NextWednesday());

        Button(cut, "Programar licencia").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, _changes));
        var leave = Assert.Single(SavedLeaves());
        Assert.Null(leave.ComplianceNote);
    }

    [Fact]
    public void in_uruguay_a_marriage_leave_longer_than_three_days_warns()
    {
        var cut = RenderFor("UY");
        var start = NextWednesday();
        cut.Find("select").Change(nameof(LeaveType.Marriage));
        cut.FindAll("input[type=date]")[0].Change(start.ToString("yyyy-MM-dd"));
        cut.FindAll("input[type=date]")[1].Change(start.AddDays(7).ToString("yyyy-MM-dd"));

        Button(cut, "Programar licencia").Click();

        cut.WaitForAssertion(() => Assert.Contains("Matrimonio: corresponden 3", cut.Find(".hf-alert-warning").TextContent));
        Assert.Empty(SavedLeaves());
    }

    [Fact]
    public void in_uruguay_the_annual_leave_balance_uses_the_uruguayan_law()
    {
        var cut = RenderFor("UY");

        var hint = cut.Find(".hf-legal-hint").TextContent;
        Assert.Contains($"Licencia anual generada en {DateTime.Today.Year - 1}", hint);
        Assert.Contains("Ley 12.590", hint);
    }
}
