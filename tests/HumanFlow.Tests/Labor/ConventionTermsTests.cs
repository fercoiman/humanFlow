using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;

namespace HumanFlow.Tests.Labor;

public sealed class ConventionTermsTests
{
    private static readonly DateOnly Hire = new(2024, 3, 1);
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(8, true)]
    [InlineData(12, true)]
    [InlineData(13, false)]
    public void probation_must_be_between_six_and_twelve_months(int months, bool valid)
        => Assert.Equal(valid, new ConventionTerms { ProbationMonths = months }.Validate().Count == 0);

    [Fact]
    public void convention_cannot_grant_less_than_the_law()
    {
        Assert.NotEmpty(new ConventionTerms { MarriageDays = 8 }.Validate());
        Assert.NotEmpty(new ConventionTerms { BirthDays = 1 }.Validate());
        Assert.NotEmpty(new ConventionTerms { ExtraVacationDays = -1 }.Validate());
        Assert.Empty(new ConventionTerms { MarriageDays = 12, BirthDays = 5, BereavementSiblingDays = 2, SeveranceCap = 1_000_000m }.Validate());
    }

    [Fact]
    public void extended_probation_notes_company_size()
    {
        Assert.Null(ConventionTerms.ProbationNote(6));
        Assert.Contains("6 a 100", ConventionTerms.ProbationNote(8));
        Assert.Contains("hasta 5", ConventionTerms.ProbationNote(12));
    }

    [Fact]
    public void entitled_days_use_the_convention_but_never_less_than_the_law()
    {
        var terms = new ConventionTerms { MarriageDays = 12, BereavementSiblingDays = 2, BereavementCloseDays = 5 };
        Assert.Equal(12, ArgentinaLct.EntitledDays(LeaveType.Marriage, null, terms));
        Assert.Equal(2, ArgentinaLct.EntitledDays(LeaveType.Paternity, null, terms));
        Assert.Equal(2, ArgentinaLct.EntitledDays(LeaveType.Bereavement, BereavementRelation.Sibling, terms));
        Assert.Equal(5, ArgentinaLct.EntitledDays(LeaveType.Bereavement, BereavementRelation.Parent, terms));
        Assert.Null(ArgentinaLct.EntitledDays(LeaveType.Bereavement, BereavementRelation.Other, terms));
        Assert.Equal(10, ArgentinaLct.EntitledDays(LeaveType.Marriage, null, new ConventionTerms { MarriageDays = 8 }));
    }

    private static LeaveContext Leave(LeaveType type, DateOnly start, int days, ConventionTerms terms) => new()
    {
        Type = type, Start = start, ExpectedReturn = start.AddDays(days), Today = D(2026, 11, 1),
        SeniorityDate = Hire, EmploymentStart = Hire, Terms = terms
    };

    [Fact]
    public void leave_warnings_use_convention_days()
    {
        var terms = new ConventionTerms { Name = "CCT 130/75", MarriageDays = 12 };
        Assert.Empty(ArgentinaLct.LeaveWarnings(Leave(LeaveType.Marriage, D(2026, 12, 7), 12, terms)));
        var w = ArgentinaLct.LeaveWarnings(Leave(LeaveType.Marriage, D(2026, 12, 7), 10, terms));
        Assert.Contains(w, x => x.Contains("convenio CCT 130/75") && x.Contains("se registran 10"));
    }

    [Fact]
    public void extra_vacation_days_raise_the_entitlement()
    {
        Assert.Equal(17, ArgentinaLct.VacationEntitlement(Hire, Hire, 2026, extraDays: 3));
        var terms = new ConventionTerms { ExtraVacationDays = 3 };
        Assert.DoesNotContain(ArgentinaLct.LeaveWarnings(Leave(LeaveType.Vacation, D(2027, 1, 4), 17, terms)), x => x.Contains("corresponden"));
        Assert.Contains(ArgentinaLct.LeaveWarnings(Leave(LeaveType.Vacation, D(2027, 1, 4), 17, ConventionTerms.Law)), x => x.Contains("corresponden 14"));
    }

    [Fact]
    public void extended_probation_changes_dismissal_rules()
    {
        TerminationContext Ctx(int months) => new()
        {
            ExitType = ExitType.Involuntary, ExitDate = D(2026, 11, 30),
            SeniorityDate = D(2026, 4, 1), EmploymentStart = D(2026, 4, 1), ProbationMonths = months
        };
        Assert.False(ArgentinaLctTermination.InProbation(Ctx(6)));
        Assert.True(ArgentinaLctTermination.InProbation(Ctx(8)));
        Assert.Empty(TerminationCompliance.Assess("AR", Ctx(8)).Warnings);
    }

    [Fact]
    public void extra_vacation_days_increase_unused_vacation_pay()
    {
        SeveranceEstimate Calc(int extra) => ArgentinaSeverance.Calculate(new SeveranceInput
        {
            Termination = new TerminationContext { ExitType = ExitType.Voluntary, ExitDate = D(2026, 11, 30), SeniorityDate = Hire, EmploymentStart = Hire },
            BestMonthlySalary = 1_000_000m,
            ExtraVacationDays = extra
        });
        decimal Vacation(SeveranceEstimate e) => e.Lines.First(l => l.Concept == "Vacaciones no gozadas").Amount;
        Assert.True(Vacation(Calc(3)) > Vacation(Calc(0)));
    }
}
