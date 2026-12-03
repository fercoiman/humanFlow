using System.Globalization;

namespace HumanFlow.Domain.Employees;

/// <summary>Tipos de entrada del historial; el orden define el desempate dentro de una misma fecha.</summary>
public enum TimelineKind
{
    Application = 1,
    Interview   = 2,
    Hire        = 3,
    Event       = 4,
    Leave       = 5,
    Position    = 6,
    Salary      = 7,
    Review      = 8,
    Termination = 9
}

public sealed record TimelineEntry(DateOnly Date, TimelineKind Kind, string Title, string? Detail);

/// <summary>Ajuste salarial; los montos solo se usan para calcular variaciones, nunca se muestran.</summary>
public sealed record SalaryPoint(DateOnly EffectiveDate, string Reason, decimal AmountLocal, decimal AmountUsd, Currency LocalCurrency = Currency.ARS);

/// <summary>Arma el historial completo del empleado, de la postulación a la baja.</summary>
public static class EmployeeTimeline
{
    private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

    public static IReadOnlyList<TimelineEntry> Build(IEnumerable<TimelineEntry> entries, IEnumerable<SalaryPoint> salaries)
        => entries
            .Concat(SalaryEntries(salaries))
            .OrderBy(e => e.Date)
            .ThenBy(e => e.Kind)
            .ToList();

    private static IEnumerable<TimelineEntry> SalaryEntries(IEnumerable<SalaryPoint> salaries)
    {
        SalaryPoint? previous = null;
        foreach (var s in salaries.OrderBy(s => s.EffectiveDate))
        {
            var detail = previous is null ? "Salario inicial" : Variation(previous, s);
            yield return new TimelineEntry(s.EffectiveDate, TimelineKind.Salary, $"Cambio salarial — {s.Reason}", detail);
            previous = s;
        }
    }

    // Comparar en ARS y en USD: en contextos inflacionarios la variación nominal en pesos
    // no refleja la evolución real del salario.
    private static string Variation(SalaryPoint previous, SalaryPoint current)
    {
        var parts = new List<string>();
        // La variación local solo tiene sentido en la misma moneda (un traslado AR→UY cambia de moneda)
        if (previous.AmountLocal > 0 && previous.LocalCurrency == current.LocalCurrency)
            parts.Add($"{current.LocalCurrency} {Percent(previous.AmountLocal, current.AmountLocal)}");
        if (previous.AmountUsd > 0 && current.AmountUsd > 0) parts.Add($"USD {Percent(previous.AmountUsd, current.AmountUsd)}");
        if (parts.Count == 0) return "Sin datos para comparar con el ajuste anterior";
        return $"{string.Join(" · ", parts)} respecto del ajuste anterior ({previous.EffectiveDate.ToString("dd/MM/yyyy", EsAr)})";
    }

    private static string Percent(decimal from, decimal to)
    {
        var pct = (to - from) / from * 100m;
        var sign = pct >= 0 ? "+" : "-";
        return $"{sign}{Math.Abs(pct).ToString("0.0", EsAr)} %";
    }
}
