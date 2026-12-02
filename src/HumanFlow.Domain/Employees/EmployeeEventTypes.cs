namespace HumanFlow.Domain.Employees;

/// <summary>Valores de <see cref="EmployeeEvent.EventType"/>.</summary>
public static class EmployeeEventTypes
{
    public const string Created  = "created";
    public const string Activated = "activated";
    public const string LeaveEdited = "leave-edited";
    public const string LeaveAnnulled = "leave-annulled";
    public const string Rehired  = "rehired";
    public const string Archived = "archived";
    public const string ApplicationLinked = "application-linked";
    public const string ApplicationUnlinked = "application-unlinked";
    public const string ImportUpdated = "import-updated";
    public const string WorkplaceChanged = "workplace-changed";
}
