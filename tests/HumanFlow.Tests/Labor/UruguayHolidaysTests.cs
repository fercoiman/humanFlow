using HumanFlow.Domain.Labor;

namespace HumanFlow.Tests.Labor;

/// <summary>
/// Fuente: Ley 16.805 con la redacción de la Ley 17.414 (IMPO, impo.com.uy/bases/leyes/16805-1996, consultada 2026-12-01):
/// art. 1 traslada los feriados (sáb/dom/lun se mantienen; mar/mié → lunes anterior; jue/vie → lunes siguiente);
/// art. 2 exceptúa Carnaval, Semana de Turismo, 1 y 6/1, 1/5, 19/6, 18/7, 25/8, 2/11 y 25/12. Solo se trasladan 19/4, 18/5 y 12/10.
/// </summary>
public sealed class UruguayHolidaysTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static HolidayKind KindOn(int year, DateOnly date)
        => Assert.Single(UruguayHolidays.Generate(year), h => h.Date == date).Kind;

    [Fact]
    public void paid_holidays_are_national()
    {
        foreach (var d in new[] { D(2026, 1, 1), D(2026, 5, 1), D(2026, 7, 18), D(2026, 8, 25), D(2026, 12, 25) })
            Assert.Equal(HolidayKind.National, KindOn(2026, d));
        Assert.Equal(5, UruguayHolidays.Generate(2026).Count(h => h.Kind == HolidayKind.National));
    }

    [Fact]
    public void working_holidays_are_non_working_day_kind()
    {
        Assert.Equal(HolidayKind.NonWorkingDay, KindOn(2026, D(2026, 1, 6)));
        Assert.Equal(HolidayKind.NonWorkingDay, KindOn(2026, D(2026, 11, 2)));
        Assert.Equal(HolidayKind.NonWorkingDay, KindOn(2026, D(2026, 6, 19)));
    }

    [Fact]
    public void carnival_and_tourism_week_follow_easter_2026()
    {
        var list = UruguayHolidays.Generate(2026);
        Assert.Contains(list, h => h.Date == D(2026, 2, 16) && h.Name == "Carnaval");
        Assert.Contains(list, h => h.Date == D(2026, 2, 17) && h.Name == "Carnaval");
        for (var d = D(2026, 3, 30); d <= D(2026, 4, 3); d = d.AddDays(1))
            Assert.Contains(list, h => h.Date == d && h.Name == "Semana de Turismo" && h.Kind == HolidayKind.NonWorkingDay);
    }

    [Theory]
    [InlineData(2026, 11, 30, 2026, 11, 30)] // lunes
    [InlineData(2026, 12, 1, 2026, 11, 30)]  // martes → lunes anterior
    [InlineData(2026, 12, 2, 2026, 11, 30)]  // miércoles → lunes anterior
    [InlineData(2026, 12, 3, 2026, 12, 7)]   // jueves → lunes siguiente
    [InlineData(2026, 12, 4, 2026, 12, 7)]   // viernes → lunes siguiente
    [InlineData(2026, 12, 5, 2026, 12, 5)]   // sábado
    [InlineData(2026, 12, 6, 2026, 12, 6)]   // domingo
    public void movable_rule(int y, int m, int d, int ey, int em, int ed)
        => Assert.Equal(D(ey, em, ed), UruguayHolidays.Movable(D(y, m, d)));

    [Fact]
    public void years_2026_and_2027_match_official_calendar()
    {
        // 2026: 19/4 domingo, 18/5 lunes, 12/10 lunes → sin traslado
        var y26 = UruguayHolidays.Generate(2026).Select(h => h.Date).ToHashSet();
        Assert.Contains(D(2026, 4, 19), y26);
        Assert.Contains(D(2026, 5, 18), y26);
        Assert.Contains(D(2026, 10, 12), y26);

        // 2027: 19/4 lunes; 18/5 martes → 17/5; 12/10 martes → 11/10. Pascua 28/3: Carnaval 8-9/2, Turismo 22-26/3
        var y27 = UruguayHolidays.Generate(2027).Select(h => h.Date).ToHashSet();
        Assert.Contains(D(2027, 4, 19), y27);
        Assert.Contains(D(2027, 5, 17), y27);
        Assert.DoesNotContain(D(2027, 5, 18), y27);
        Assert.Contains(D(2027, 10, 11), y27);
        Assert.DoesNotContain(D(2027, 10, 12), y27);
        Assert.Contains(D(2027, 2, 8), y27);
        Assert.Contains(D(2027, 3, 26), y27);
        // exceptuados: 19/6/2027 es sábado y no se traslada
        Assert.Contains(D(2027, 6, 19), y27);
    }

    [Fact]
    public void every_date_appears_once()
    {
        foreach (var year in new[] { 2026, 2027, 2028, 2029 })
        {
            var list = UruguayHolidays.Generate(year);
            Assert.Equal(list.Count, list.Select(h => h.Date).Distinct().Count());
        }
    }
}
