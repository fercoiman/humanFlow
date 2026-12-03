using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Reports;

namespace HumanFlow.Tests.Reports;

public sealed class HeadcountMathTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Theory]
    [InlineData(ExitType.Voluntary, ExitCategory.Voluntary)]
    [InlineData(ExitType.Abandonment, ExitCategory.Voluntary)]
    [InlineData(ExitType.Involuntary, ExitCategory.Involuntary)]
    [InlineData(ExitType.DismissalForCause, ExitCategory.Involuntary)]
    [InlineData(ExitType.Retirement, ExitCategory.Other)]
    [InlineData(ExitType.MutualAgreement, ExitCategory.Other)]
    [InlineData(ExitType.EndOfContract, ExitCategory.Other)]
    public void exit_categories(ExitType type, ExitCategory expected)
        => Assert.Equal(expected, HeadcountMath.Categorize(type));

    [Fact]
    public void seniority_bands_on_boundaries()
    {
        var since = D(2021, 6, 1);
        Assert.Equal("Menos de 1 año", HeadcountMath.SeniorityBand(since, D(2022, 5, 31)));
        Assert.Equal("1 a 3 años", HeadcountMath.SeniorityBand(since, D(2022, 6, 1)));
        Assert.Equal("3 a 5 años", HeadcountMath.SeniorityBand(since, D(2024, 6, 1)));
        Assert.Equal("5 a 10 años", HeadcountMath.SeniorityBand(since, D(2026, 6, 1)));
        Assert.Equal("Más de 10 años", HeadcountMath.SeniorityBand(since, D(2031, 6, 1)));
        Assert.Equal(["Menos de 1 año", "1 a 3 años", "3 a 5 años", "5 a 10 años", "Más de 10 años"], HeadcountMath.SeniorityBands);
    }

    [Fact]
    public void turnover_with_zero_headcount_is_zero()
        => Assert.Equal(0m, HeadcountMath.TurnoverRate(2, 0));

    [Fact]
    public void turnover_rounds_to_one_decimal()
    {
        Assert.Equal(8.0m, HeadcountMath.TurnoverRate(3, 37.5));
        Assert.Equal(33.3m, HeadcountMath.TurnoverRate(1, 3));
    }
}
