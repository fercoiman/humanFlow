using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;

namespace HumanFlow.Web.Components.Pages.Employees;

/// <summary>Textos y estado de las licencias, compartidos por el legajo y sus pestañas.</summary>
public static class LeaveText
{
    /// <summary>Nota guardada con la licencia: motivo de la excepción y advertencias vigentes al registrarla.</summary>
    public static string? ComplianceText(string? reason, IReadOnlyList<string> warnings)
    {
        if (warnings.Count == 0) return null;
        var text = $"Motivo: {reason!.Trim()} | Advertencias: {string.Join(" ", warnings)}";
        return text.Length <= 2000 ? text : text[..2000];
    }

    public static string? ComplianceReason(string? note)
    {
        if (string.IsNullOrEmpty(note) || !note.StartsWith("Motivo: ")) return note;
        var end = note.IndexOf(" | Advertencias:", StringComparison.Ordinal);
        return end < 0 ? note["Motivo: ".Length..] : note["Motivo: ".Length..end];
    }

    public static string Days(int n) => n == 1 ? "1 día" : $"{n} días";

    public static string RelationName(BereavementRelation r) => r switch
    {
        BereavementRelation.SpouseOrPartner => "Cónyuge o conviviente",
        BereavementRelation.Child           => "Hijo/a",
        BereavementRelation.Parent          => "Padre o madre",
        BereavementRelation.Sibling         => "Hermano/a",
        _                                   => "Otro"
    };

    public static LeaveState StateOf(EmployeeLeave l)
        => EmploymentLifecycle.StateOf(l.StartDate, l.ReturnDate, DateOnly.FromDateTime(DateTime.Today));

    public static LeaveSpan Span(EmployeeLeave l) => new(l.StartDate, l.ExpectedReturnDate, l.ReturnDate);

    public static string StateLabel(LeaveState s) => s switch
    {
        LeaveState.Scheduled  => "Programada",
        LeaveState.InProgress => "En curso",
        _                     => "Finalizada"
    };

    public static string StateClass(LeaveState s) => s switch
    {
        LeaveState.Scheduled  => "hf-badge hf-badge-info",
        LeaveState.InProgress => "hf-badge hf-badge-warning",
        _                     => "hf-badge hf-badge-neutral"
    };

    public static string Summary(LeaveType type, DateOnly start, DateOnly? ret)
        => $"{LeaveText.TypeName(type)} desde {start:dd/MM/yyyy}" + (ret is DateOnly r ? $" hasta {r:dd/MM/yyyy}" : " (en curso)");

    public static string TypeName(LeaveType t) => t switch
    {
        LeaveType.Vacation    => "Vacaciones",
        LeaveType.Sickness    => "Enfermedad",
        LeaveType.Maternity   => "Maternidad",
        LeaveType.Paternity   => "Paternidad",
        LeaveType.Study       => "Examen / estudio",
        LeaveType.Marriage    => "Matrimonio",
        LeaveType.Bereavement => "Fallecimiento de familiar",
        LeaveType.Unpaid      => "Sin goce de haberes",
        LeaveType.Other       => "Otra",
        LeaveType.Adoption    => "Adopción",
        LeaveType.BloodDonation => "Donación de sangre",
        LeaveType.MedicalExam => "Exámenes médicos",
        LeaveType.DisabilityCare => "Cuidado por discapacidad",
        _                     => t.ToString()
    };
}
