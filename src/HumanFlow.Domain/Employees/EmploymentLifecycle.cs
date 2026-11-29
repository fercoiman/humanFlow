namespace HumanFlow.Domain.Employees;

/// <summary>Reglas de activación de legajos y de licencias. Devuelven el mensaje de error o null.</summary>
public static class EmploymentLifecycle
{
    public static string? ValidateActivation(EmployeeStatus status, DateOnly? hireDate)
    {
        if (status != EmployeeStatus.Draft)
            return "Solo se puede activar un legajo en estado Borrador.";
        if (hireDate is null)
            return "La fecha de ingreso es obligatoria.";
        return null;
    }

    /// <param name="employmentStart">Inicio de la relación laboral vigente (ingreso o último reingreso).</param>
    /// <param name="previousLeaves">Licencias anteriores como (inicio, reincorporación).</param>
    public static string? ValidateLeaveStart(EmployeeStatus status, DateOnly start, DateOnly? expectedReturn,
                                             DateOnly? employmentStart, DateOnly today,
                                             IEnumerable<(DateOnly Start, DateOnly? Return)> previousLeaves)
    {
        if (status != EmployeeStatus.Active)
            return "Solo se puede iniciar una licencia para un empleado activo.";
        if (start > today)
            return "La fecha de inicio no puede ser futura.";
        if (employmentStart is not null && start < employmentStart)
            return "La licencia no puede comenzar antes del ingreso del empleado.";
        if (expectedReturn is not null && expectedReturn <= start)
            return "La reincorporación prevista debe ser posterior al inicio.";
        if (previousLeaves.Any(l => l.Return is null || start < l.Return))
            return "La licencia se superpone con otra licencia registrada.";
        return null;
    }

    public static string? ValidateLeaveReturn(EmployeeStatus status, DateOnly leaveStart, DateOnly returnDate, DateOnly today)
    {
        if (status != EmployeeStatus.OnLeave)
            return "El empleado no está de licencia.";
        // El mismo día se admite (0 días): corrige licencias cargadas por error o con inicio aproximado
        if (returnDate < leaveStart)
            return "La reincorporación no puede ser anterior al inicio de la licencia.";
        if (returnDate > today)
            return "La fecha de reincorporación no puede ser futura.";
        return null;
    }
}
