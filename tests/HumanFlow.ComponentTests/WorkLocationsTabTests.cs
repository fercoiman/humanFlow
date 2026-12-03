using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Components.Pages.MasterData;

namespace HumanFlow.ComponentTests;

/// <summary>
/// Sedes: el país y la provincia de una sede definen ley y feriados de los legajos que la usan.
/// Si ya figura en el historial, cambiarlos reescribiría el pasado: hay que crear otra sede.
/// </summary>
public sealed class WorkLocationsTabTests : ComponentTestBase
{
    private const string InUseMessage =
        "Esta sede figura en el historial de lugares de trabajo: su país y provincia no se pueden cambiar. " +
        "Si la sede se mudó, cree una nueva y desactive esta.";

    private WorkLocation SeedMontevideo(bool inUse)
    {
        SignInWith("UY", Permissions.MasterDataRead, Permissions.MasterDataManage);
        var location = new WorkLocation { TenantId = TenantId, Name = "Montevideo – Casa central", CountryCode = "UY", StateName = "Montevideo" };
        using var db = NewDb();
        db.WorkLocations.Add(location);
        if (inUse)
        {
            var employee = new Employee { TenantId = TenantId, EmployeeNumber = "EMP-0001", FirstName = "Ana", LastName = "Paz" };
            db.Employees.Add(employee);
            db.EmployeeWorkplaces.Add(new EmployeeWorkplace
            {
                TenantId = TenantId, EmployeeId = employee.Id, StartDate = new DateOnly(2024, 1, 15),
                Mode = WorkMode.OnSite, WorkLocationId = location.Id
            });
        }
        db.SaveChanges();
        return location;
    }

    private IRenderedComponent<WorkLocationsTab> RenderAndEdit()
    {
        Access(); // fija el tenant del DbContext como lo hace la página
        var cut = Render<WorkLocationsTab>(p => p.Add(x => x.TenantId, TenantId).Add(x => x.CanManage, true).Add(x => x.DefaultCountry, "UY"));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Editar").Click();
        return cut;
    }

    private static void Save(IRenderedComponent<WorkLocationsTab> cut)
        => cut.FindAll("button").First(b => b.TextContent.Trim() == "Guardar").Click();

    private WorkLocation Stored(Guid id)
    {
        using var db = NewDb();
        return db.WorkLocations.Single(l => l.Id == id);
    }

    [Fact]
    public void the_country_of_a_location_in_use_cannot_change()
    {
        var location = SeedMontevideo(inUse: true);
        var cut = RenderAndEdit();

        cut.Find("#wl-country").Change("AR");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Equal(InUseMessage, cut.Find(".hf-alert-error").TextContent.Trim()));
        Assert.Equal("UY", Stored(location.Id).CountryCode);
    }

    [Fact]
    public void the_province_of_a_location_in_use_cannot_change()
    {
        var location = SeedMontevideo(inUse: true);
        var cut = RenderAndEdit();

        cut.Find("#wl-state").Change("Canelones");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Equal(InUseMessage, cut.Find(".hf-alert-error").TextContent.Trim()));
        Assert.Equal("Montevideo", Stored(location.Id).StateName);
    }

    [Fact]
    public void a_location_in_use_can_be_renamed_and_its_province_spelling_fixed()
    {
        var location = SeedMontevideo(inUse: true);
        var cut = RenderAndEdit();

        cut.Find("#wl-name").Input("Montevideo – Sede central");
        cut.Find("#wl-state").Change("MONTEVIDEO ");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Equal("Montevideo – Sede central", Stored(location.Id).Name));
        Assert.Empty(cut.FindAll(".hf-alert-error"));
    }

    [Fact]
    public void a_location_not_in_use_can_change_country()
    {
        var location = SeedMontevideo(inUse: false);
        var cut = RenderAndEdit();

        cut.Find("#wl-country").Change("AR");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Equal("AR", Stored(location.Id).CountryCode));
    }
}
