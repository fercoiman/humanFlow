using HumanFlow.Domain.Employees;

namespace HumanFlow.Tests.Employees;

/// <summary>Sueldos en la moneda local del empleado (ARS o UYU) o en dólares, siempre con su equivalente en USD.</summary>
public sealed class SalaryAmountsTests
{
    [Fact]
    public void ars_salary_keeps_amount_and_converts_to_usd()
        => Assert.Equal((1_000_000m, 1_000m), SalaryAmounts.Compute(Currency.ARS, 1_000_000m, Currency.ARS, 1_000m));

    [Fact]
    public void usd_salary_converts_to_local()
        => Assert.Equal((80_000m, 2_000m), SalaryAmounts.Compute(Currency.USD, 2_000m, Currency.UYU, 40m));

    [Fact]
    public void uyu_salary_for_uruguay()
        => Assert.Equal((80_000m, 2_000m), SalaryAmounts.Compute(Currency.UYU, 80_000m, Currency.UYU, 40m));

    [Fact]
    public void amounts_are_rounded_to_cents()
        => Assert.Equal((100m, 0.33m), SalaryAmounts.Compute(Currency.ARS, 100m, Currency.ARS, 300m));

    [Fact]
    public void foreign_local_currency_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => SalaryAmounts.Compute(Currency.ARS, 100m, Currency.UYU, 40m));
        Assert.Throws<ArgumentException>(() => SalaryAmounts.Compute(Currency.ARS, 100m, Currency.ARS, 0m));
    }

    [Theory]
    [InlineData("UY", Currency.UYU)]
    [InlineData("AR", Currency.ARS)]
    [InlineData("PA", Currency.ARS)]
    [InlineData(null, Currency.ARS)]
    public void local_currency_by_law_country(string? country, Currency expected)
        => Assert.Equal(expected, Currencies.LocalFor(country));

    [Fact]
    public void symbols()
    {
        Assert.Equal("$", Currencies.Symbol(Currency.ARS));
        Assert.Equal("$U", Currencies.Symbol(Currency.UYU));
        Assert.Equal("USD", Currencies.Symbol(Currency.USD));
    }
}
