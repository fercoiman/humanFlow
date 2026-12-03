using AngleSharp.Dom;
using HumanFlow.Domain.Employees;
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

    private IRenderedComponent<EmployeeLeavesTab> RenderFor(string country)
    {
        SignInWith(country, Permissions.EmployeesRead, Permissions.LeavesManage);
        var employee = new Employee
        {
            TenantId = TenantId, EmployeeNumber = "EMP-0001", FirstName = "Ana", LastName = "Prueba",
            Status = EmployeeStatus.Active, HireDate = DateOnly.FromDateTime(DateTime.Today).AddYears(-3)
        };
        using (var db = NewDb())
        {
            db.Employees.Add(employee);
            db.SaveChanges();
        }

        EmployeeCalendar calendar;
        using (var db = NewDb()) calendar = WorkplaceCalendar.LoadAsync(db, TenantId, employee.Id).GetAwaiter().GetResult();

        var access = Access();
        return Render<EmployeeLeavesTab>(p => p
            .Add(x => x.Employee, employee)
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
    public void outside_argentina_the_lct_does_not_apply_and_the_leave_is_saved_directly()
    {
        var cut = RenderFor("UY");
        FillVacation(cut, NextWednesday());

        Button(cut, "Programar licencia").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, _changes));
        var leave = Assert.Single(SavedLeaves());
        Assert.Null(leave.ComplianceNote);
    }
}
