namespace HumanFlow.Domain.Labor;

/// <summary>
/// Feriados nacionales de Uruguay (Ley 16.805 con la redacción de la Ley 17.414).
/// Los no laborables pagos son <see cref="HolidayKind.National"/>; los laborables (incluidos Carnaval y
/// Semana de Turismo) son <see cref="HolidayKind.NonWorkingDay"/>: el tenant decide si los da libres.
/// </summary>
public static class UruguayHolidays
{
    public static IReadOnlyList<HolidayDefinition> Generate(int year)
    {
        var list = new List<HolidayDefinition>();
        void Add(DateOnly d, string name, HolidayKind kind = HolidayKind.NonWorkingDay)
        {
            if (list.All(h => h.Date != d)) list.Add(new HolidayDefinition(d, name, kind));
        }
        DateOnly D(int m, int d) => new(year, m, d);

        // No laborables pagos
        Add(D(1, 1),   "Año Nuevo", HolidayKind.National);
        Add(D(5, 1),   "Día de los Trabajadores", HolidayKind.National);
        Add(D(7, 18),  "Jura de la Constitución", HolidayKind.National);
        Add(D(8, 25),  "Declaratoria de la Independencia", HolidayKind.National);
        Add(D(12, 25), "Día de la Familia", HolidayKind.National);

        // Laborables según la Pascua (no se trasladan)
        var easter = ArgentinaHolidays.EasterSunday(year);
        Add(easter.AddDays(-48), "Carnaval");
        Add(easter.AddDays(-47), "Carnaval");
        for (var i = -6; i <= -2; i++)
            Add(easter.AddDays(i), "Semana de Turismo");

        // Laborables fijos (art. 2: no se trasladan)
        Add(D(1, 6),  "Día de los Niños (Reyes)");
        Add(D(6, 19), "Natalicio de José Gervasio Artigas");
        Add(D(11, 2), "Día de los Difuntos");

        // Laborables trasladables (art. 1)
        Add(Movable(D(4, 19)),  "Desembarco de los 33 Orientales");
        Add(Movable(D(5, 18)),  "Batalla de Las Piedras");
        Add(Movable(D(10, 12)), "Día de la Diversidad Cultural");

        return list.OrderBy(h => h.Date).ToList();
    }

    /// <summary>Sábado, domingo y lunes se mantienen; martes y miércoles pasan al lunes anterior; jueves y viernes, al lunes siguiente.</summary>
    public static DateOnly Movable(DateOnly d) => d.DayOfWeek switch
    {
        DayOfWeek.Tuesday   => d.AddDays(-1),
        DayOfWeek.Wednesday => d.AddDays(-2),
        DayOfWeek.Thursday  => d.AddDays(4),
        DayOfWeek.Friday    => d.AddDays(3),
        _ => d
    };
}
