using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Components.Pages.MasterData.Tabs;

namespace HumanFlow.ComponentTests;

/// <summary>Pestaña Feriados: un día ya cargado para un país y provincia no se carga dos veces.</summary>
public sealed class HolidaysTabTests : ComponentTestBase
{
    private static readonly DateOnly Day = new(2026, 7, 6);

    private IRenderedComponent<HolidaysTab> RenderWithCordobaHoliday()
    {
        SignInWith("AR", Permissions.MasterDataRead, Permissions.MasterDataManage);
        using (var db = NewDb())
        {
            db.Holidays.Add(new Holiday
            {
                TenantId = TenantId, CountryCode = "AR", StateName = "Córdoba", Date = Day,
                Name = "Feriado provincial", Kind = HolidayKind.Local
            });
            db.SaveChanges();
        }
        var access = Access();
        return Render<HolidaysTab>(p => p.Add(x => x.TenantId, TenantId).Add(x => x.Access, access).Add(x => x.TenantCountry, "AR"));
    }

    private static void AddDay(IRenderedComponent<HolidaysTab> cut, string province)
    {
        cut.FindAll("button").First(b => b.TextContent.Trim() == "+ Nuevo día").Click();
        cut.Find(".hf-add-form input[type=date]").Change(Day.ToString("yyyy-MM-dd"));
        cut.Find(".hf-add-form input[placeholder='Todo el país']").Change(province);
        cut.FindAll(".hf-add-form input")[1].Input("Otro feriado");
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Guardar").Click();
    }

    private int HolidaysOn(DateOnly day)
    {
        using var db = NewDb();
        return db.Holidays.Count(h => h.Date == day && !h.IsDeleted);
    }

    [Theory]
    [InlineData("Córdoba")]
    [InlineData("Cordoba")]
    [InlineData(" córdoba ")]
    public void the_same_province_is_detected_regardless_of_accents_case_or_spaces(string province)
    {
        var cut = RenderWithCordobaHoliday();

        AddDay(cut, province);

        cut.WaitForAssertion(() => Assert.Equal("Ya hay un día cargado en esa fecha para ese país y provincia.",
            cut.Find(".invalid-feedback").TextContent.Trim()));
        Assert.Equal(1, HolidaysOn(Day));
    }

    [Fact]
    public void another_province_can_have_a_holiday_the_same_day()
    {
        var cut = RenderWithCordobaHoliday();

        AddDay(cut, "Mendoza");

        cut.WaitForAssertion(() => Assert.Equal(2, HolidaysOn(Day)));
    }
}
