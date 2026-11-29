namespace HumanFlow.Domain.Labor;

public sealed record HolidayDefinition(DateOnly Date, string Name, HolidayKind Kind);

/// <summary>
/// Feriados nacionales de Argentina según la Ley 27.399: inamovibles, trasladables y días no laborables.
/// Los puentes turísticos los fija cada año la Jefatura de Gabinete: solo se incluyen los ya publicados.
/// </summary>
public static class ArgentinaHolidays
{
    /// <summary>Días no laborables con fines turísticos publicados (Resolución JGM 164/2025 para 2026).</summary>
    private static readonly Dictionary<int, DateOnly[]> Bridges = new()
    {
        [2026] = [new(2026, 3, 23), new(2026, 7, 10), new(2026, 12, 7)]
    };

    public static bool HasPublishedBridges(int year) => Bridges.ContainsKey(year);

    public static IReadOnlyList<HolidayDefinition> Generate(int year)
    {
        var list = new List<HolidayDefinition>();
        void Add(DateOnly d, string name, HolidayKind kind = HolidayKind.National)
        {
            if (list.All(h => h.Date != d)) list.Add(new HolidayDefinition(d, name, kind));
        }
        DateOnly D(int m, int d) => new(year, m, d);

        // Inamovibles
        Add(D(1, 1),   "Año Nuevo");
        Add(D(3, 24),  "Día Nacional de la Memoria por la Verdad y la Justicia");
        Add(D(4, 2),   "Día del Veterano y de los Caídos en la Guerra de Malvinas");
        Add(D(5, 1),   "Día del Trabajador");
        Add(D(5, 25),  "Día de la Revolución de Mayo");
        Add(D(6, 20),  "Paso a la Inmortalidad del Gral. Manuel Belgrano");
        Add(D(7, 9),   "Día de la Independencia");
        Add(D(12, 8),  "Día de la Inmaculada Concepción de María");
        Add(D(12, 25), "Navidad");

        // Según la Pascua
        var easter = EasterSunday(year);
        Add(easter.AddDays(-48), "Carnaval");
        Add(easter.AddDays(-47), "Carnaval");
        Add(easter.AddDays(-2),  "Viernes Santo");
        Add(easter.AddDays(-3),  "Jueves Santo", HolidayKind.NonWorkingDay);

        // Trasladables (art. 6 Ley 27.399)
        Add(Movable(D(6, 17)),  "Paso a la Inmortalidad del Gral. Martín Miguel de Güemes");
        Add(Movable(D(8, 17)),  "Paso a la Inmortalidad del Gral. José de San Martín");
        Add(Movable(D(10, 12)), "Día del Respeto a la Diversidad Cultural");
        Add(Movable(D(11, 20)), "Día de la Soberanía Nacional");

        if (Bridges.TryGetValue(year, out var bridges))
            foreach (var b in bridges)
                Add(b, "Día no laborable con fines turísticos", HolidayKind.NonWorkingDay);

        return list.OrderBy(h => h.Date).ToList();
    }

    /// <summary>Martes y miércoles pasan al lunes anterior; jueves y viernes, al lunes siguiente.</summary>
    public static DateOnly Movable(DateOnly d) => d.DayOfWeek switch
    {
        DayOfWeek.Tuesday   => d.AddDays(-1),
        DayOfWeek.Wednesday => d.AddDays(-2),
        DayOfWeek.Thursday  => d.AddDays(4),
        DayOfWeek.Friday    => d.AddDays(3),
        _                   => d
    };

    /// <summary>Domingo de Pascua (algoritmo gregoriano anónimo).</summary>
    public static DateOnly EasterSunday(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100, d = b / 4, e = b % 4;
        int f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
        int month = (h + l - 7 * m + 114) / 31, day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }
}
