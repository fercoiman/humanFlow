using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;

namespace HumanFlow.Tests.Labor;

/// <summary>Licencias de la ley uruguaya (MTSS/IMPO): licencia anual y licencias especiales. Solo advierten.</summary>
public sealed class UruguayLeaveTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static LeaveContext Ctx(LeaveType type, DateOnly start, DateOnly? ret, int? vacationYear = null,
        BereavementRelation? relation = null, DateOnly? seniority = null, int? weeklyHours = null, params LeaveRecord[] others) => new()
    {
        Type = type, Start = start, Return = ret, VacationYear = vacationYear, Relation = relation, Today = start,
        SeniorityDate = seniority ?? D(2020, 1, 1), EmploymentStart = seniority ?? D(2020, 1, 1), WeeklyHours = weeklyHours, Others = others
    };

    [Fact]
    public void annual_leave_counts_saturdays_but_not_sundays_or_holidays()
        // lun 02/03 a dom 08/03 con feriado el jueves 05/03: lun, mar, mié, vie, sáb
        => Assert.Equal(5, UruguayLeave.CountLeaveDays(D(2026, 3, 2), D(2026, 3, 9), new HashSet<DateOnly> { D(2026, 3, 5) }));

    [Theory]
    [InlineData(4, 20)]
    [InlineData(5, 21)]
    [InlineData(8, 21)]
    [InlineData(9, 22)]
    [InlineData(13, 23)]
    public void seniority_adds_one_day_at_five_years_then_every_four(int years, int days)
        => Assert.Equal(days, UruguayLeave.AnnualDaysBySeniority(D(2026 - years, 12, 31), 2026));

    [Fact]
    public void proportional_leave_for_partial_first_year()
    {
        Assert.Equal(10, UruguayLeave.AnnualEntitlement(D(2026, 7, 1), D(2026, 7, 1), 2026, 0));   // 6 meses × 1,66
        Assert.Equal(20, UruguayLeave.AnnualEntitlement(D(2025, 3, 1), D(2025, 3, 1), 2026, 0));
        Assert.Equal(23, UruguayLeave.AnnualEntitlement(D(2025, 3, 1), D(2025, 3, 1), 2026, 3));  // + convenio
        Assert.Equal(0, UruguayLeave.AnnualEntitlement(D(2027, 2, 1), D(2027, 2, 1), 2026, 0));
    }

    [Fact]
    public void vacation_year_is_the_generation_year()
        => Assert.Equal(2025, UruguayLeave.DefaultVacationYear(D(2026, 2, 10)));

    [Theory]
    [InlineData(30, 6)]
    [InlineData(40, 9)]
    [InlineData(48, 12)]
    [InlineData(null, 12)]
    public void study_days_by_weekly_hours(int? hours, int days)
        => Assert.Equal(days, UruguayLeave.StudyDays(hours));

    [Theory]
    [InlineData(LeaveType.Paternity, null, 3)]
    [InlineData(LeaveType.Marriage, null, 3)]
    [InlineData(LeaveType.Bereavement, BereavementRelation.Parent, 3)]
    [InlineData(LeaveType.Maternity, null, 84)]
    [InlineData(LeaveType.Adoption, null, 42)]
    [InlineData(LeaveType.BloodDonation, null, 1)]
    [InlineData(LeaveType.MedicalExam, null, 1)]
    [InlineData(LeaveType.DisabilityCare, null, 10)]
    public void special_leave_days(LeaveType type, BereavementRelation? relation, int days)
        => Assert.Equal(days, UruguayLeave.LegalDays(type, relation, null));

    [Fact]
    public void compliant_leaves_have_no_warnings()
    {
        Assert.Empty(UruguayLeave.LeaveWarnings(Ctx(LeaveType.Marriage, D(2026, 3, 2), D(2026, 3, 5))));
        Assert.Empty(UruguayLeave.LeaveWarnings(Ctx(LeaveType.Vacation, D(2026, 3, 2), D(2026, 3, 25), vacationYear: 2025)));
    }

    [Fact]
    public void exceeding_the_days_warns()
        => Assert.Contains(UruguayLeave.LeaveWarnings(Ctx(LeaveType.Marriage, D(2026, 3, 2), D(2026, 3, 9))), w => w.Contains("corresponden 3"));

    [Fact]
    public void annual_leave_outside_the_following_year_warns()
        => Assert.Contains(UruguayLeave.LeaveWarnings(Ctx(LeaveType.Vacation, D(2028, 3, 1), D(2028, 3, 10), vacationYear: 2026)),
            w => w.Contains("año siguiente"));

    [Fact]
    public void split_annual_leave_with_a_short_part_warns()
    {
        var other = new LeaveRecord(LeaveType.Vacation, D(2026, 1, 5), D(2026, 1, 22), 2025);
        Assert.Contains(UruguayLeave.LeaveWarnings(Ctx(LeaveType.Vacation, D(2026, 3, 2), D(2026, 3, 5), vacationYear: 2025, others: other)),
            w => w.Contains("10 días"));
    }

    [Fact]
    public void study_leave_warnings()
    {
        var newcomer = UruguayLeave.LeaveWarnings(Ctx(LeaveType.Study, D(2026, 3, 2), D(2026, 3, 3), seniority: D(2026, 1, 15)));
        Assert.Contains(newcomer, w => w.Contains("6 meses"));
        var longStretch = UruguayLeave.LeaveWarnings(Ctx(LeaveType.Study, D(2026, 3, 2), D(2026, 3, 6)));
        Assert.Contains(longStretch, w => w.Contains("3 días"));
    }

    [Fact]
    public void second_medical_exam_in_the_year_warns()
    {
        var earlier = new LeaveRecord(LeaveType.MedicalExam, D(2026, 2, 3), D(2026, 2, 4), null);
        Assert.Contains(UruguayLeave.LeaveWarnings(Ctx(LeaveType.MedicalExam, D(2026, 5, 4), D(2026, 5, 5), others: earlier)),
            w => w.Contains("una vez al año"));
    }

    [Fact]
    public void bereavement_of_a_relative_not_covered_warns()
        => Assert.Contains(UruguayLeave.LeaveWarnings(Ctx(LeaveType.Bereavement, D(2026, 3, 2), D(2026, 3, 5), relation: BereavementRelation.Other)),
            w => w.Contains("familiar"));

    [Fact]
    public void leave_compliance_dispatches_uruguay()
        => Assert.NotEmpty(LeaveCompliance.Warnings("UY", Ctx(LeaveType.Marriage, D(2026, 3, 2), D(2026, 3, 9))));

    [Fact]
    public void leave_laws_for_country()
    {
        Assert.Equal(ArgentinaLct.DefaultVacationYear(D(2026, 2, 10)), LeaveLaws.For("AR")!.DefaultVacationYear(D(2026, 2, 10)));
        Assert.Equal(2025, LeaveLaws.For("UY")!.DefaultVacationYear(D(2026, 2, 10)));
        Assert.Null(LeaveLaws.For("PA"));
        Assert.Equal(ArgentinaLct.VacationEntitlement(D(2015, 3, 1), D(2015, 3, 1), 2026, null, 2),
            LeaveLaws.For("AR")!.VacationEntitlement(D(2015, 3, 1), D(2015, 3, 1), 2026, ArgentinaLct.NoHolidays, 2));
    }
}
