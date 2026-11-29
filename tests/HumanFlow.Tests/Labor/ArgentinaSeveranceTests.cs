using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;

namespace HumanFlow.Tests.Labor;

public sealed class ArgentinaSeveranceTests
{
    private static readonly DateOnly Hire = new(2024, 3, 1);
    private const decimal Salary = 1_000_000m;
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static SeveranceEstimate Calc(ExitType type, DateOnly exit, DateOnly? notice = null, DateOnly? start = null,
                                          decimal salary = Salary, decimal? cap = null, params TerminationLeave[] leaves)
        => ArgentinaSeverance.Calculate(new SeveranceInput
        {
            Termination = new TerminationContext
            {
                ExitType = type, ExitDate = exit, NoticeDate = notice,
                SeniorityDate = start ?? Hire, EmploymentStart = start ?? Hire, Leaves = leaves
            },
            BestMonthlySalary = salary,
            ConventionCap = cap
        });

    private static decimal Line(SeveranceEstimate e, string concept)
        => e.Lines.FirstOrDefault(l => l.Concept.StartsWith(concept))?.Amount ?? 0m;

    [Theory]
    [InlineData(2024, 6, 1, 0)]   // exactamente 3 meses: no supera
    [InlineData(2024, 6, 2, 1)]
    [InlineData(2026, 3, 1, 2)]
    [InlineData(2026, 11, 30, 3)] // 2 años y 9 meses
    public void seniority_years_round_up_fractions_over_three_months(int y, int m, int d, int expected)
        => Assert.Equal(expected, ArgentinaSeverance.SeniorityYears(Hire, new DateOnly(y, m, d)));

    [Fact]
    public void dismissal_without_notice_includes_seniority_notice_and_final_settlement()
    {
        var e = Calc(ExitType.Involuntary, D(2026, 11, 30));
        Assert.Equal(3_000_000m, Line(e, "Indemnización por antigüedad"));
        Assert.Equal(1_000_000m, Line(e, "Indemnización sustitutiva de preaviso"));
        Assert.Equal(83_333.33m, Line(e, "SAC sobre preaviso"));
        Assert.Equal(0m, Line(e, "Integración"));               // egreso el último día del mes
        Assert.Equal(1_000_000m, Line(e, "Días trabajados"));
        Assert.Equal(415_760.87m, Line(e, "SAC proporcional"));  // 153 de 184 días del semestre
        Assert.Equal(512_400m, Line(e, "Vacaciones no gozadas")); // 14 × 334/365 = 12,81 días × 40.000
    }

    [Fact]
    public void mid_month_dismissal_without_notice_adds_month_integration()
    {
        var e = Calc(ExitType.Involuntary, D(2026, 11, 15));
        Assert.Equal(500_000m, Line(e, "Integración del mes de despido"));
        Assert.Equal(41_666.67m, Line(e, "SAC sobre integración"));
    }

    [Fact]
    public void served_notice_removes_substitute_compensation_and_integration()
    {
        var e = Calc(ExitType.Involuntary, D(2026, 11, 30), notice: D(2026, 10, 30));
        Assert.Equal(0m, Line(e, "Indemnización sustitutiva"));
        Assert.Equal(0m, Line(e, "Integración"));
        Assert.Equal(3_000_000m, Line(e, "Indemnización por antigüedad"));
    }

    [Fact]
    public void partial_notice_pays_the_missing_days()
    {
        // notificado 15/11, se cumple 15/12 (30 días); egreso 30/11: faltan 15
        var e = Calc(ExitType.Involuntary, D(2026, 11, 30), notice: D(2026, 11, 15));
        Assert.Equal(500_000m, Line(e, "Indemnización sustitutiva de preaviso"));
    }

    [Fact]
    public void probation_dismissal_only_pays_final_settlement()
    {
        var e = Calc(ExitType.Involuntary, D(2026, 11, 30), start: D(2026, 8, 1));
        Assert.Equal(0m, Line(e, "Indemnización por antigüedad"));
        Assert.Equal(0m, Line(e, "Indemnización sustitutiva"));
        Assert.True(Line(e, "Días trabajados") > 0);
        Assert.Contains(e.Notes, n => n.Contains("período de prueba"));
    }

    [Fact]
    public void convention_cap_is_limited_by_the_67_percent_floor()
    {
        Assert.Equal(3 * 2_010_000m, Line(Calc(ExitType.Involuntary, D(2026, 11, 30), salary: 3_000_000m, cap: 1_000_000m), "Indemnización por antigüedad"));
        Assert.Equal(3 * 2_500_000m, Line(Calc(ExitType.Involuntary, D(2026, 11, 30), salary: 3_000_000m, cap: 2_500_000m), "Indemnización por antigüedad"));
        Assert.Equal(3 * 3_000_000m, Line(Calc(ExitType.Involuntary, D(2026, 11, 30), salary: 3_000_000m, cap: 5_000_000m), "Indemnización por antigüedad"));
    }

    [Fact]
    public void resignation_only_pays_final_settlement()
    {
        var e = Calc(ExitType.Voluntary, D(2026, 11, 30));
        Assert.Equal(0m, Line(e, "Indemnización"));
        Assert.True(Line(e, "SAC proporcional") > 0);
    }

    [Fact]
    public void protected_dismissal_adds_a_year_of_salaries()
    {
        var marriage = new TerminationLeave(LeaveType.Marriage, D(2026, 10, 1), D(2026, 10, 11), null);
        Assert.Equal(13_000_000m, Line(Calc(ExitType.Involuntary, D(2026, 11, 30), leaves: marriage), "Indemnización agravada por matrimonio"));
        Assert.Equal(0m, Line(Calc(ExitType.Voluntary, D(2026, 11, 30), leaves: marriage), "Indemnización agravada"));
    }

    [Fact]
    public void no_salary_gives_no_estimate()
        => Assert.Empty(Calc(ExitType.Involuntary, D(2026, 11, 30), salary: 0).Lines);
}
