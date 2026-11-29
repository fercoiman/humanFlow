namespace HumanFlow.Domain.Employees;

/// <summary>Licencia vista como intervalo, para validar superposiciones.</summary>
public sealed record LeaveSpan(DateOnly Start, DateOnly? ExpectedReturn, DateOnly? Return);

public enum LeaveState
{
    /// <summary>Empieza en el futuro: el empleado sigue activo hasta esa fecha.</summary>
    Scheduled = 1,
    /// <summary>Empezó y no tiene reincorporación registrada.</summary>
    InProgress = 2,
    /// <summary>Tiene reincorporación registrada.</summary>
    Finished = 3
}

/// <summary>Reglas de activación de legajos y de licencias. Las validaciones devuelven el mensaje de error o null.</summary>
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

    public static LeaveState StateOf(DateOnly start, DateOnly? returnDate, DateOnly today)
        => returnDate is not null ? LeaveState.Finished
         : start > today          ? LeaveState.Scheduled
         :                          LeaveState.InProgress;

    /// <summary>La licencia ya debería estar en curso: empezó y no tiene reincorporación.</summary>
    public static bool IsDue(DateOnly start, DateOnly? returnDate, DateOnly today)
        => returnDate is null && start <= today;

    /// <summary>
    /// Fin a efectos de superposición: la reincorporación real; si no hay, la prevista;
    /// sin ninguna de las dos, la licencia queda abierta.
    /// </summary>
    public static DateOnly EffectiveEnd(LeaveSpan l) => l.Return ?? l.ExpectedReturn ?? DateOnly.MaxValue;

    private static bool Overlaps(DateOnly start, DateOnly end, LeaveSpan other)
        => start < EffectiveEnd(other) && other.Start < end;

    /// <param name="employmentStart">Inicio de la relación laboral vigente (ingreso o último reingreso).</param>
    /// <param name="otherLeaves">Las demás licencias vigentes del empleado.</param>
    public static string? ValidateLeaveStart(EmployeeStatus status, DateOnly start, DateOnly? expectedReturn,
                                             DateOnly? employmentStart, DateOnly today,
                                             IEnumerable<LeaveSpan> otherLeaves)
    {
        var scheduled = start > today;
        if (!scheduled && status != EmployeeStatus.Active)
            return "Solo se puede iniciar una licencia para un empleado activo.";
        if (scheduled && status is not (EmployeeStatus.Active or EmployeeStatus.OnLeave))
            return "Solo se pueden programar licencias para empleados activos o de licencia.";
        if (employmentStart is not null && start < employmentStart)
            return "La licencia no puede comenzar antes del ingreso del empleado.";
        if (expectedReturn is not null && expectedReturn <= start)
            return "La reincorporación prevista debe ser posterior al inicio.";
        if (scheduled && expectedReturn is null)
            return "Para programar una licencia indique la reincorporación prevista.";
        if (otherLeaves.Any(o => Overlaps(start, expectedReturn ?? DateOnly.MaxValue, o)))
            return "La licencia se superpone con otra licencia registrada o programada.";
        return null;
    }

    /// <param name="nextScheduledStart">Inicio de la próxima licencia programada, si hay.</param>
    public static string? ValidateLeaveReturn(EmployeeStatus status, DateOnly leaveStart, DateOnly returnDate, DateOnly today,
                                              DateOnly? nextScheduledStart = null)
    {
        if (status != EmployeeStatus.OnLeave)
            return "El empleado no está de licencia.";
        // El mismo día se admite (0 días): corrige licencias cargadas por error o con inicio aproximado
        if (returnDate < leaveStart)
            return "La reincorporación no puede ser anterior al inicio de la licencia.";
        if (returnDate > today)
            return "La fecha de reincorporación no puede ser futura.";
        if (nextScheduledStart is DateOnly next && returnDate > next)
            return $"La reincorporación no puede ser posterior al inicio de la licencia programada ({next:dd/MM/yyyy}).";
        return null;
    }

    /// <summary>Edición de una licencia existente.</summary>
    /// <param name="isInProgressNow">La licencia está hoy en curso.</param>
    /// <param name="otherLeaves">Las demás licencias vigentes del empleado.</param>
    public static string? ValidateLeaveEdit(EmployeeStatus status, bool isInProgressNow, DateOnly start, DateOnly? expectedReturn,
                                            DateOnly? returnDate, DateOnly? employmentStart, DateOnly today,
                                            IEnumerable<LeaveSpan> otherLeaves)
    {
        if (status is not (EmployeeStatus.Active or EmployeeStatus.OnLeave))
            return "Solo se pueden editar licencias de empleados activos o de licencia.";
        if (employmentStart is not null && start < employmentStart)
            return "La licencia no puede comenzar antes del ingreso del empleado.";
        if (expectedReturn is not null && expectedReturn <= start)
            return "La reincorporación prevista debe ser posterior al inicio.";
        if (returnDate is not null && returnDate < start)
            return "La reincorporación no puede ser anterior al inicio de la licencia.";
        if (returnDate is not null && returnDate > today)
            return "La fecha de reincorporación no puede ser futura.";
        if (start > today && expectedReturn is null)
            return "Para programar una licencia indique la reincorporación prevista.";

        var others = otherLeaves.ToList();
        var willBeInProgress = StateOf(start, returnDate, today) == LeaveState.InProgress;
        if (willBeInProgress && !isInProgressNow
            && (status != EmployeeStatus.Active || others.Any(o => StateOf(o.Start, o.Return, today) == LeaveState.InProgress)))
            return "Solo puede haber una licencia en curso y el empleado debe estar activo para reabrirla.";

        if (others.Any(o => Overlaps(start, returnDate ?? expectedReturn ?? DateOnly.MaxValue, o)))
            return "La licencia se superpone con otra licencia registrada o programada.";
        return null;
    }
}
