namespace HumanFlow.Domain.Employees;

/// <summary>
/// Montos de un sueldo: en la moneda local del empleado y su equivalente en dólares, con el tipo de cambio
/// expresado en moneda local por dólar.
/// </summary>
public static class SalaryAmounts
{
    public static (decimal Local, decimal Usd) Compute(Currency currency, decimal amount, Currency local, decimal ratePerUsd)
    {
        if (ratePerUsd <= 0) throw new ArgumentException("El tipo de cambio debe ser mayor a cero.", nameof(ratePerUsd));
        if (currency != local && currency != Currency.USD)
            throw new ArgumentException($"El sueldo debe estar en {local} o en USD.", nameof(currency));
        return currency == Currency.USD
            ? (Math.Round(amount * ratePerUsd, 2), Math.Round(amount, 2))
            : (Math.Round(amount, 2), Math.Round(amount / ratePerUsd, 2));
    }
}
