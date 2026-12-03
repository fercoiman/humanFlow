using HumanFlow.Domain.Employees;

namespace HumanFlow.Domain.Reports;

/// <summary>Cómo se cuenta un egreso en la rotación.</summary>
public enum ExitCategory { Voluntary, Involuntary, Other }

/// <summary>Cálculos de los informes de dotación.</summary>
public static class HeadcountMath
{
    public static ExitCategory Categorize(ExitType type) => type switch
    {
        ExitType.Voluntary or ExitType.Abandonment             => ExitCategory.Voluntary,
        ExitType.Involuntary or ExitType.DismissalForCause     => ExitCategory.Involuntary,
        _                                                      => ExitCategory.Other
    };

    public static IReadOnlyList<string> SeniorityBands { get; } =
        ["Menos de 1 año", "1 a 3 años", "3 a 5 años", "5 a 10 años", "Más de 10 años"];

    /// <summary>Rango por años cumplidos entre <paramref name="since"/> y <paramref name="at"/>.</summary>
    public static string SeniorityBand(DateOnly since, DateOnly at)
    {
        var years = at.Year - since.Year;
        if (at < since.AddYears(years)) years--;
        return years switch
        {
            < 1  => SeniorityBands[0],
            < 3  => SeniorityBands[1],
            < 5  => SeniorityBands[2],
            < 10 => SeniorityBands[3],
            _    => SeniorityBands[4]
        };
    }

    /// <summary>Bajas sobre la dotación promedio, en porcentaje con un decimal. Sin dotación, 0.</summary>
    public static decimal TurnoverRate(int exits, double averageHeadcount)
        => averageHeadcount <= 0 ? 0m : Math.Round((decimal)(exits / averageHeadcount * 100), 1);
}
