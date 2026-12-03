using System.Globalization;

namespace HumanFlow.Web.Components.Shared.Charts;

/// <summary>Un dato de un gráfico: etiqueta y valor.</summary>
public sealed record ChartPoint(string Label, decimal Value);

internal static class ChartFormat
{
    private static readonly CultureInfo Display = CultureInfo.GetCultureInfo("es-AR");

    /// <summary>Número en el SVG (atributos): siempre con punto.</summary>
    public static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Valor visible para el usuario, con formato local.</summary>
    public static string Value(decimal value, string format, string suffix) => value.ToString(format, Display) + suffix;
}
