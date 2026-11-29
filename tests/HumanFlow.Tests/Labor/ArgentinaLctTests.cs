using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;

namespace HumanFlow.Tests.Labor;

public sealed class ArgentinaLctTests
{
    private static readonly DateOnly Today = new(2026, 11, 29); // domingo
    private static readonly DateOnly Hire  = new(2024, 3, 1);
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static LeaveContext Ctx(LeaveType type, DateOnly start, int? days, bool isNew = false,
                                    BereavementRelation? relation = null, DateOnly? birth = null,
                                    DateOnly? seniority = null, bool dependents = false,
                                    params LeaveRecord[] others)
        => new()
        {
            Type = type, Start = start, ExpectedReturn = days is int n ? start.AddDays(n) : null,
            Relation = relation, ExpectedBirthDate = birth, IsNew = isNew, Today = Today,
            SeniorityDate = seniority ?? Hire, EmploymentStart = seniority ?? Hire,
            HasFamilyDependents = dependents, Others = others
        };

    private static IReadOnlyList<string> Warn(LeaveContext c) => LeaveCompliance.Warnings("AR", c);

    // ── Vacaciones ──────────────────────────────────────────────

    [Theory]
    [InlineData(2024, 3, 1, 14)]
    [InlineData(2021, 12, 31, 14)] // exactamente 5 años al 31/12: no supera
    [InlineData(2021, 3, 1, 21)]
    [InlineData(2016, 1, 1, 28)]
    [InlineData(2000, 1, 1, 35)]
    public void vacation_days_depend_on_seniority_at_december_31(int y, int m, int d, int expected)
        => Assert.Equal(expected, ArgentinaLct.VacationDaysBySeniority(new DateOnly(y, m, d), 2026));

    [Fact]
    public void less_than_half_year_worked_gives_one_day_every_twenty()
    {
        // 1/11/2026 al 31/12/2026: 44 días hábiles → 2 días
        Assert.Equal(2, ArgentinaLct.VacationEntitlement(D(2026, 11, 1), D(2026, 11, 1), 2026));
        Assert.Equal(14, ArgentinaLct.VacationEntitlement(D(2026, 3, 2), D(2026, 3, 2), 2026));
        Assert.Equal(0, ArgentinaLct.VacationEntitlement(D(2027, 1, 4), D(2027, 1, 4), 2026));
    }

    [Theory]
    [InlineData(2027, 1, 15, 2026)]
    [InlineData(2026, 12, 1, 2026)]
    [InlineData(2026, 7, 1, 2026)]
    public void vacation_period_follows_the_start_date(int y, int m, int d, int expected)
        => Assert.Equal(expected, ArgentinaLct.DefaultVacationYear(new DateOnly(y, m, d)));

    [Fact]
    public void compliant_vacation_has_no_warnings()
        => Assert.Empty(Warn(Ctx(LeaveType.Vacation, D(2027, 1, 4), 14, isNew: true)));

    [Fact]
    public void vacation_over_entitlement_warns()
    {
        var taken = new LeaveRecord(LeaveType.Vacation, D(2026, 12, 7), D(2026, 12, 14), null);
        Assert.Contains(Warn(Ctx(LeaveType.Vacation, D(2027, 1, 4), 14, others: taken)), w => w.Contains("corresponden 14"));
    }

    [Fact]
    public void vacation_segment_shorter_than_seven_days_warns()
        => Assert.Contains(Warn(Ctx(LeaveType.Vacation, D(2027, 1, 4), 5)), w => w.Contains("al menos 7"));

    [Fact]
    public void vacation_out_of_season_warns()
        => Assert.Contains(Warn(Ctx(LeaveType.Vacation, D(2027, 7, 5), 7)), w => w.Contains("1/10 y el 30/4"));

    [Fact]
    public void vacation_must_start_on_monday()
        => Assert.Contains(Warn(Ctx(LeaveType.Vacation, D(2027, 1, 5), 7)), w => w.Contains("lunes"));

    [Fact]
    public void new_vacation_needs_thirty_days_notice()
    {
        Assert.Contains(Warn(Ctx(LeaveType.Vacation, D(2026, 12, 7), 7, isNew: true)), w => w.Contains("30 días"));
        Assert.DoesNotContain(Warn(Ctx(LeaveType.Vacation, D(2026, 12, 7), 7, isNew: false)), w => w.Contains("30 días"));
    }

    // ── Licencias especiales ────────────────────────────────────

    [Fact]
    public void marriage_is_ten_days_and_more_is_an_exception()
    {
        Assert.Empty(Warn(Ctx(LeaveType.Marriage, D(2026, 12, 7), 10)));
        Assert.Contains(Warn(Ctx(LeaveType.Marriage, D(2026, 12, 7), 12)), w => w.Contains("adicionales"));
        Assert.Contains(Warn(Ctx(LeaveType.Marriage, D(2026, 12, 7), 8)), w => w.Contains("se registran 8"));
    }

    [Fact]
    public void birth_leave_must_include_a_working_day()
    {
        Assert.Empty(Warn(Ctx(LeaveType.Paternity, D(2026, 12, 7), 2)));
        // sábado y domingo: ningún día hábil
        Assert.Contains(Warn(Ctx(LeaveType.Paternity, D(2026, 12, 5), 2)), w => w.Contains("art. 160"));
    }

    [Fact]
    public void bereavement_days_depend_on_relation()
    {
        Assert.Contains(Warn(Ctx(LeaveType.Bereavement, D(2026, 12, 7), 3)), w => w.Contains("parentesco"));
        Assert.Empty(Warn(Ctx(LeaveType.Bereavement, D(2026, 12, 7), 3, relation: BereavementRelation.Parent)));
        Assert.Empty(Warn(Ctx(LeaveType.Bereavement, D(2026, 12, 7), 1, relation: BereavementRelation.Sibling)));
        Assert.Contains(Warn(Ctx(LeaveType.Bereavement, D(2026, 12, 7), 3, relation: BereavementRelation.Sibling)), w => w.Contains("adicionales"));
        Assert.Contains(Warn(Ctx(LeaveType.Bereavement, D(2026, 12, 7), 1, relation: BereavementRelation.Other)), w => w.Contains("no está contemplado"));
    }

    [Fact]
    public void study_leave_is_capped_at_ten_days_per_year()
    {
        Assert.Empty(Warn(Ctx(LeaveType.Study, D(2026, 12, 7), 2)));
        LeaveRecord[] previous =
        [
            new(LeaveType.Study, D(2026, 3, 2), D(2026, 3, 4), null),
            new(LeaveType.Study, D(2026, 6, 1), D(2026, 6, 3), null),
            new(LeaveType.Study, D(2026, 7, 6), D(2026, 7, 8), null),
            new(LeaveType.Study, D(2026, 8, 3), D(2026, 8, 5), null),
            new(LeaveType.Study, D(2026, 9, 7), D(2026, 9, 9), null)
        ];
        Assert.Contains(Warn(Ctx(LeaveType.Study, D(2026, 12, 7), 2, others: previous)), w => w.Contains("máximo legal"));
    }

    [Fact]
    public void maternity_is_ninety_days_starting_thirty_to_forty_five_days_before_birth()
    {
        var birth = D(2027, 3, 1);
        Assert.Empty(Warn(Ctx(LeaveType.Maternity, birth.AddDays(-45), 90, birth: birth)));
        Assert.Empty(Warn(Ctx(LeaveType.Maternity, birth.AddDays(-30), 90, birth: birth)));
        Assert.Contains(Warn(Ctx(LeaveType.Maternity, birth.AddDays(-20), 90, birth: birth)), w => w.Contains("al menos 30"));
        Assert.Contains(Warn(Ctx(LeaveType.Maternity, birth.AddDays(-60), 90, birth: birth)), w => w.Contains("hasta 45"));
        Assert.Contains(Warn(Ctx(LeaveType.Maternity, birth.AddDays(-45), 60, birth: birth)), w => w.Contains("90 días"));
        Assert.Contains(Warn(Ctx(LeaveType.Maternity, birth.AddDays(-45), 90)), w => w.Contains("fecha probable"));
    }

    // ── Enfermedad inculpable ───────────────────────────────────

    [Theory]
    [InlineData(2024, false, 3)]
    [InlineData(2024, true, 6)]
    [InlineData(2020, false, 6)]
    [InlineData(2020, true, 12)]
    public void sickness_paid_period_depends_on_seniority_and_dependents(int hireYear, bool dependents, int months)
        => Assert.Equal(months, ArgentinaLct.SicknessPaidMonths(new DateOnly(hireYear, 1, 1), Today, dependents));

    [Fact]
    public void sickness_beyond_paid_period_warns()
    {
        Assert.Contains(Warn(Ctx(LeaveType.Sickness, Today, 100)), w => w.Contains("art. 208"));
        Assert.Empty(Warn(Ctx(LeaveType.Sickness, Today, 100, dependents: true)));
        Assert.Empty(Warn(Ctx(LeaveType.Sickness, Today, null)));
    }

    // ── País del tenant ─────────────────────────────────────────

    [Theory]
    [InlineData("UY")]
    [InlineData("CL")]
    [InlineData(null)]
    public void rules_apply_only_to_argentine_tenants(string? country)
    {
        var c = Ctx(LeaveType.Vacation, D(2027, 7, 6), 3, isNew: true);
        Assert.NotEmpty(LeaveCompliance.Warnings("AR", c));
        Assert.Empty(LeaveCompliance.Warnings(country, c));
    }
}
