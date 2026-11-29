namespace HumanFlow.Domain.Employees;

/// <summary>Cómo se computa la antigüedad al reingresar un empleado al mismo legajo.</summary>
public enum SeniorityOnRehire
{
    /// <summary>Se mantiene la fecha de antigüedad que tenía (o la de ingreso original).</summary>
    KeepOriginal = 1,
    /// <summary>La antigüedad arranca de cero en la fecha de reingreso.</summary>
    Restart = 2,
    /// <summary>Se reconoce una fecha indicada explícitamente.</summary>
    Custom = 3
}

public static class RehirePolicy
{
    /// <summary>Devuelve el mensaje de error o null si el reingreso es válido.</summary>
    public static string? Validate(DateOnly rehireDate, DateOnly? lastExitDate, SeniorityOnRehire option, DateOnly? customDate)
    {
        if (lastExitDate is not null && rehireDate <= lastExitDate)
            return "La fecha de reingreso debe ser posterior a la última fecha de egreso.";
        if (option == SeniorityOnRehire.Custom)
        {
            if (customDate is null)
                return "Indique la fecha de antigüedad reconocida.";
            if (customDate > rehireDate)
                return "La fecha de antigüedad no puede ser posterior al reingreso.";
        }
        return null;
    }

    /// <param name="currentSeniorityDate">Antigüedad vigente antes del reingreso (SeniorityDate ?? HireDate).</param>
    public static DateOnly ResolveSeniorityDate(DateOnly? currentSeniorityDate, DateOnly rehireDate,
                                                SeniorityOnRehire option, DateOnly? customDate)
        => option switch
        {
            SeniorityOnRehire.KeepOriginal => currentSeniorityDate ?? rehireDate,
            SeniorityOnRehire.Restart      => rehireDate,
            SeniorityOnRehire.Custom       => customDate ?? rehireDate,
            _                              => rehireDate
        };
}
