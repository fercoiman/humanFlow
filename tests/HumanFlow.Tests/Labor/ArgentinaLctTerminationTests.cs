using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;

namespace HumanFlow.Tests.Labor;

public sealed class ArgentinaLctTerminationTests
{
    private static readonly DateOnly Hire = new(2024, 3, 1);
    private static readonly DateOnly Exit = new(2026, 11, 30);
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static TerminationContext Ctx(ExitType type, DateOnly? notice = null, DateOnly? start = null,
                                          bool rehire = false, DateOnly? seniority = null, DateOnly? exit = null,
                                          params TerminationLeave[] leaves)
        => new()
        {
            ExitType = type, ExitDate = exit ?? Exit, NoticeDate = notice,
            SeniorityDate = seniority ?? start ?? Hire, EmploymentStart = start ?? Hire,
            IsRehire = rehire, Leaves = leaves
        };

    private static TerminationAssessment Assess(TerminationContext c) => TerminationCompliance.Assess("AR", c);

    [Fact]
    public void dismissal_in_probation_needs_no_notice()
    {
        var a = Assess(Ctx(ExitType.Involuntary, start: D(2026, 8, 1)));
        Assert.Contains(a.Info, i => i.Contains("período de prueba hasta el 01/02/2027"));
        Assert.Empty(a.Warnings);
    }

    [Fact]
    public void rehire_has_no_new_probation_period()
    {
        var a = Assess(Ctx(ExitType.Involuntary, start: D(2026, 8, 1), rehire: true, seniority: Hire));
        Assert.Contains(a.Info, i => i.Contains("reingreso"));
        Assert.Contains(a.Warnings, w => w.Contains("indemnización sustitutiva"));
    }

    [Fact]
    public void dismissal_without_notice_date_warns_substitute_compensation()
    {
        var a = Assess(Ctx(ExitType.Involuntary));
        Assert.Contains(a.Info, i => i.Contains("preaviso de 1 mes"));
        Assert.Contains(a.Warnings, w => w.Contains("indemnización sustitutiva de 1 mes"));
    }

    [Fact]
    public void notice_must_be_fully_served()
    {
        Assert.Empty(Assess(Ctx(ExitType.Involuntary, notice: D(2026, 10, 30))).Warnings);
        Assert.Contains(Assess(Ctx(ExitType.Involuntary, notice: D(2026, 11, 15))).Warnings, w => w.Contains("se cumple el 15/12/2026"));
    }

    [Fact]
    public void five_years_of_seniority_doubles_notice()
    {
        Assert.Equal(2, ArgentinaLctTermination.EmployerNoticeMonths(D(2020, 1, 1), Exit));
        Assert.Equal(1, ArgentinaLctTermination.EmployerNoticeMonths(D(2022, 1, 1), Exit));
        Assert.Contains(Assess(Ctx(ExitType.Involuntary, notice: D(2026, 10, 30), seniority: D(2020, 1, 1))).Warnings,
                        w => w.Contains("se cumple el 30/12/2026"));
    }

    [Fact]
    public void dismissal_near_childbirth_is_protected()
    {
        var maternity = new TerminationLeave(LeaveType.Maternity, D(2026, 4, 17), D(2026, 7, 16), D(2026, 6, 1));
        Assert.Contains(Assess(Ctx(ExitType.Involuntary, notice: D(2026, 10, 30), leaves: maternity)).Warnings, w => w.Contains("maternidad"));
        Assert.DoesNotContain(Assess(Ctx(ExitType.Involuntary, notice: D(2027, 1, 1), exit: D(2027, 2, 1), leaves: maternity)).Warnings,
                              w => w.Contains("maternidad"));
    }

    [Fact]
    public void dismissal_near_marriage_is_protected_even_with_cause()
    {
        var marriage = new TerminationLeave(LeaveType.Marriage, D(2026, 10, 1), D(2026, 10, 11), null);
        Assert.Contains(Assess(Ctx(ExitType.DismissalForCause, leaves: marriage)).Warnings, w => w.Contains("matrimonio"));
        Assert.Empty(Assess(Ctx(ExitType.Voluntary, leaves: marriage)).Warnings);
    }

    [Fact]
    public void dismissal_during_paid_sickness_warns()
    {
        var sick = new TerminationLeave(LeaveType.Sickness, D(2026, 11, 20), null, null);
        Assert.Contains(Assess(Ctx(ExitType.Involuntary, notice: D(2026, 10, 30), leaves: sick)).Warnings, w => w.Contains("art. 213"));
    }

    [Fact]
    public void resignation_and_cause_dismissal_inform_formalities()
    {
        Assert.Contains(Assess(Ctx(ExitType.Voluntary)).Info, i => i.Contains("art. 240"));
        Assert.Contains(Assess(Ctx(ExitType.DismissalForCause)).Info, i => i.Contains("art. 243"));
        Assert.Contains(Assess(Ctx(ExitType.Abandonment)).Info, i => i.Contains("art. 244"));
    }

    [Theory]
    [InlineData("UY")]
    [InlineData(null)]
    public void termination_rules_apply_only_to_argentine_tenants(string? country)
    {
        var a = TerminationCompliance.Assess(country, Ctx(ExitType.Involuntary));
        Assert.Empty(a.Info);
        Assert.Empty(a.Warnings);
    }
}
