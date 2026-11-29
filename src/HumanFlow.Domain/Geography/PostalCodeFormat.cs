using System.Text.RegularExpressions;

namespace HumanFlow.Domain.Geography;

/// <summary>
/// Valida y normaliza códigos postales según el país (código ISO).
/// El código postal es opcional: vacío se normaliza a null.
/// </summary>
public static class PostalCodeFormat
{
    private sealed record Rule(Regex Pattern, bool StripSpaces, string Message);

    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(100);

    private static readonly Dictionary<string, Rule> Rules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AR"] = new(new Regex(@"^[A-Z]\d{4}([A-Z]{3})?$", RegexOptions.None, Timeout), true,
                     "Formato inválido para Argentina. Use letra de provincia + 4 dígitos (ej. C1426) o CPA completo (ej. C1426ABC)."),
        ["CL"] = new(new Regex(@"^\d{7}$", RegexOptions.None, Timeout), true,
                     "Formato inválido para Chile. Use 7 dígitos (ej. 8320000)."),
        ["UY"] = new(new Regex(@"^\d{5}$", RegexOptions.None, Timeout), true,
                     "Formato inválido para Uruguay. Use 5 dígitos (ej. 11000)."),
    };

    private static readonly Rule Default = new(
        new Regex(@"^[A-Z0-9][A-Z0-9 \-]{1,8}[A-Z0-9]$", RegexOptions.None, Timeout), false,
        "Formato inválido. Use entre 3 y 10 caracteres: letras, dígitos, espacios o guiones.");

    public static bool TryNormalize(string? input, string? countryIsoCode,
                                    out string? normalized, out string? error)
    {
        normalized = null;
        error      = null;
        if (string.IsNullOrWhiteSpace(input)) return true;

        var rule      = countryIsoCode is not null && Rules.TryGetValue(countryIsoCode.Trim(), out var r) ? r : Default;
        var candidate = input.Trim().ToUpperInvariant();
        if (rule.StripSpaces) candidate = candidate.Replace(" ", "");

        if (!rule.Pattern.IsMatch(candidate))
        {
            error = rule.Message;
            return false;
        }

        normalized = candidate;
        return true;
    }
}
