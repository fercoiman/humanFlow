using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;

namespace HumanFlow.Tests.Labor;

public sealed class ArgentinaHolidaysTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static HashSet<DateOnly> National(int year)
        => ArgentinaHolidays.Generate(year).Where(h => h.Kind == HolidayKind.National).Select(h => h.Date).ToHashSet();

    [Fact]
    public void national_holidays_2026_match_the_official_calendar()
    {
        DateOnly[] expected =
        [
            D(2026, 1, 1), D(2026, 2, 16), D(2026, 2, 17), D(2026, 3, 24), D(2026, 4, 2), D(2026, 4, 3),
            D(2026, 5, 1), D(2026, 5, 25), D(2026, 6, 15), D(2026, 6, 20), D(2026, 7, 9), D(2026, 8, 17),
            D(2026, 10, 12), D(2026, 11, 23), D(2026, 12, 8), D(2026, 12, 25)
        ];
        Assert.Equal(expected, National(2026).Order());
    }

    [Fact]
    public void non_working_days_2026_include_published_bridges()
    {
        var nonWorking = ArgentinaHolidays.Generate(2026).Where(h => h.Kind == HolidayKind.NonWorkingDay).Select(h => h.Date).ToList();
        Assert.Equal([D(2026, 3, 23), D(2026, 7, 10), D(2026, 12, 7)], nonWorking);
        // Jueves Santo 2026 coincide con Malvinas: queda el feriado
        Assert.Contains(ArgentinaHolidays.Generate(2026), h => h.Date == D(2026, 4, 2) && h.Kind == HolidayKind.National);
    }

    [Theory]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2028, 4, 16)]
    public void easter_sunday(int year, int month, int day)
        => Assert.Equal(new DateOnly(year, month, day), ArgentinaHolidays.EasterSunday(year));

    [Fact]
    public void movable_holidays_go_to_the_nearest_monday()
    {
        Assert.Equal(D(2027, 6, 21), ArgentinaHolidays.Movable(D(2027, 6, 17)));  // jueves → lunes siguiente
        Assert.Equal(D(2027, 8, 16), ArgentinaHolidays.Movable(D(2027, 8, 17)));  // martes → lunes anterior
        Assert.Equal(D(2026, 6, 15), ArgentinaHolidays.Movable(D(2026, 6, 17)));  // miércoles → lunes anterior
        Assert.Equal(D(2027, 11, 20), ArgentinaHolidays.Movable(D(2027, 11, 20))); // sábado: no se mueve
        Assert.False(ArgentinaHolidays.HasPublishedBridges(2027));
    }

    // ── LCT con calendario ──────────────────────────────────────

    [Fact]
    public void working_days_exclude_holidays()
    {
        // 1/11 al 31/12/2026: 44 días de lunes a viernes; feriados 23/11, 8/12 y 25/12
        Assert.Equal(44, ArgentinaLct.CountWeekdays(D(2026, 11, 1), D(2027, 1, 1)));
        Assert.Equal(41, ArgentinaLct.CountWorkingDays(D(2026, 11, 1), D(2027, 1, 1), National(2026)));
    }

    [Fact]
    public void vacation_may_start_the_day_after_a_monday_holiday()
    {
        var holidays = National(2026);
        Assert.False(ArgentinaLct.IsValidVacationStart(D(2026, 10, 13)));
        Assert.True(ArgentinaLct.IsValidVacationStart(D(2026, 10, 13), holidays));
        Assert.False(ArgentinaLct.IsValidVacationStart(D(2026, 10, 12), holidays));
        Assert.True(ArgentinaLct.IsValidVacationStart(D(2026, 10, 19), holidays));
    }

    [Fact]
    public void special_leave_on_holidays_must_include_a_working_day()
    {
        LeaveContext Ctx(IReadOnlySet<DateOnly> holidays) => new()
        {
            Type = LeaveType.Paternity, Start = D(2026, 10, 11), ExpectedReturn = D(2026, 10, 13),
            Today = D(2026, 10, 1), SeniorityDate = D(2024, 3, 1), EmploymentStart = D(2024, 3, 1),
            NonWorkingDays = holidays
        };
        Assert.DoesNotContain(ArgentinaLct.LeaveWarnings(Ctx(ArgentinaLct.NoHolidays)), w => w.Contains("art. 160"));
        Assert.Contains(ArgentinaLct.LeaveWarnings(Ctx(National(2026))), w => w.Contains("art. 160"));
    }
}
