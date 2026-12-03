using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Components.Pages.Employees.Tabs;
using HumanFlow.Web.Data;

namespace HumanFlow.ComponentTests;

/// <summary>Un empleado de Montevideo cobra en pesos uruguayos (o en dólares), no en pesos argentinos.</summary>
public sealed class SalaryTabTests : ComponentTestBase
{
    [Fact]
    public void uruguayan_employee_salary_is_saved_in_uyu()
    {
        SignInWith("AR", Permissions.CompensationRead, Permissions.CompensationManage);
        var mvd = new WorkLocation { TenantId = TenantId, Name = "Montevideo", CountryCode = "UY" };
        var employee = new Employee { TenantId = TenantId, EmployeeNumber = "EMP-001", FirstName = "Ana", LastName = "Paz", HireDate = new DateOnly(2024, 1, 15) };
        using (var db = NewDb())
        {
            db.WorkLocations.Add(mvd);
            db.Employees.Add(employee);
            db.EmployeeWorkplaces.Add(new EmployeeWorkplace { TenantId = TenantId, EmployeeId = employee.Id, StartDate = new DateOnly(2024, 1, 15), Mode = WorkMode.OnSite, WorkLocationId = mvd.Id });
            db.SaveChanges();
        }
        var calendar = new EmployeeCalendar(
            [new EmployeeWorkplace { TenantId = TenantId, EmployeeId = employee.Id, StartDate = new DateOnly(2024, 1, 15), Mode = WorkMode.OnSite, WorkLocationId = mvd.Id }],
            new Dictionary<Guid, WorkLocation> { [mvd.Id] = mvd }, [], "AR");

        var cut = Render<EmployeeSalaryTab>(p => p
            .Add(x => x.Employee, employee).Add(x => x.Access, Access()).Add(x => x.Calendar, calendar).Add(x => x.Salaries, []));
        cut.FindAll("button").First(b => b.TextContent.Contains("Registrar cambio")).Click();

        Assert.Equal("UYU", cut.Find("label[for=salARS]").TextContent.Trim());
        Assert.Contains("UYU por USD", cut.Markup);

        cut.FindAll("input[type=number]")[0].Input("80000");
        cut.FindAll("input[type=number]")[1].Input("40");
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Guardar").Click();

        cut.WaitForAssertion(() =>
        {
            using var db = NewDb();
            var salary = Assert.Single(db.SalaryHistories.Where(s => s.EmployeeId == employee.Id));
            Assert.Equal(Currency.UYU, salary.Currency);
            Assert.Equal(Currency.UYU, salary.LocalCurrency);
            Assert.Equal(80_000m, salary.GrossAmountLocal);
            Assert.Equal(2_000m, salary.GrossAmountUSD);
        });
    }
}
