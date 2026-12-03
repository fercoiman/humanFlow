namespace HumanFlow.Domain.Employees;

/// <summary>Moneda de un sueldo. El valor numérico se guarda en la base: no cambiar los existentes.</summary>
public enum Currency
{
    ARS = 1,
    USD = 2,
    UYU = 3
}

public static class Currencies
{
    /// <summary>Moneda local según el país cuya ley rige al empleado. Sin moneda propia cargada, pesos argentinos.</summary>
    public static Currency LocalFor(string? countryCode) => countryCode switch
    {
        "UY" => Currency.UYU,
        _    => Currency.ARS
    };

    public static string Symbol(Currency currency) => currency switch
    {
        Currency.ARS => "$",
        Currency.UYU => "$U",
        Currency.USD => "USD",
        _ => currency.ToString()
    };
}
