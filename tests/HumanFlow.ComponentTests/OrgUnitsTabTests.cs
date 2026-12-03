using AngleSharp.Dom;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Components.Pages.MasterData.Tabs;

namespace HumanFlow.ComponentTests;

/// <summary>Pestaña Sectores de Datos maestros: permisos en pantalla, alta con validación y control del servidor.</summary>
public sealed class OrgUnitsTabTests : ComponentTestBase
{
    private IRenderedComponent<OrgUnitsTab> RenderTab()
    {
        var access = Access();
        return Render<OrgUnitsTab>(p => p.Add(x => x.TenantId, TenantId).Add(x => x.Access, access));
    }

    private void SeedUnit(string name)
    {
        using var db = NewDb();
        db.OrganizationUnits.Add(new OrganizationUnit { TenantId = TenantId, Name = name });
        db.SaveChanges();
    }

    private static IElement Button(IRenderedComponent<OrgUnitsTab> cut, string text)
        => cut.FindAll("button").First(b => b.TextContent.Trim() == text);

    private static bool HasButton(IRenderedComponent<OrgUnitsTab> cut, string text)
        => cut.FindAll("button").Any(b => b.TextContent.Trim() == text);

    [Fact]
    public void read_only_user_sees_the_list_without_edit_buttons()
    {
        SignInWith("AR", Permissions.MasterDataRead);
        SeedUnit("Finanzas");

        var cut = RenderTab();

        cut.WaitForAssertion(() => Assert.Contains("Finanzas", cut.Markup));
        Assert.False(HasButton(cut, "+ Nuevo sector"));
        Assert.False(HasButton(cut, "Editar"));
        Assert.False(HasButton(cut, "✕"));
    }

    [Fact]
    public void manager_creates_a_sector()
    {
        SignInWith("AR", Permissions.MasterDataRead, Permissions.MasterDataManage);
        var cut = RenderTab();

        Button(cut, "+ Nuevo sector").Click();
        cut.Find("input[placeholder='Ej. Recursos Humanos']").Input("  Logística  ");
        cut.Find("input[placeholder='HR']").Input("LOG");
        Button(cut, "Guardar").Click();

        cut.WaitForAssertion(() => Assert.Contains("1 sector(es)", cut.Markup));
        Assert.Contains("Logística", cut.Find("tbody").TextContent);
        Assert.Empty(cut.FindAll(".hf-add-form"));

        using var db = NewDb();
        var saved = Assert.Single(db.OrganizationUnits);
        Assert.Equal(("Logística", "LOG", TenantId), (saved.Name, saved.Code, saved.TenantId));
    }

    [Fact]
    public void name_is_required()
    {
        SignInWith("AR", Permissions.MasterDataRead, Permissions.MasterDataManage);
        var cut = RenderTab();

        Button(cut, "+ Nuevo sector").Click();
        Button(cut, "Guardar").Click();

        cut.WaitForAssertion(() => Assert.Equal("El nombre es requerido.", cut.Find(".invalid-feedback").TextContent.Trim()));
        using var db = NewDb();
        Assert.Empty(db.OrganizationUnits);
    }

    [Fact]
    public void server_rejects_saving_when_the_permission_was_revoked_after_opening_the_screen()
    {
        SignInWith("AR", Permissions.MasterDataRead, Permissions.MasterDataManage);
        var cut = RenderTab();
        Button(cut, "+ Nuevo sector").Click();
        cut.Find("input[placeholder='Ej. Recursos Humanos']").Input("Compras");

        Revoke(Permissions.MasterDataManage);
        Button(cut, "Guardar").Click();

        cut.WaitForAssertion(() =>
            Assert.Equal("No tiene permisos para realizar esta acción.", cut.Find(".hf-alert-error").TextContent.Trim()));
        using var db = NewDb();
        Assert.Empty(db.OrganizationUnits);
    }
}
