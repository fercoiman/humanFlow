namespace HumanFlow.Web.Components.Pages.Employees;

/// <summary>Postulación que se puede vincular (o ya está vinculada) a un legajo.</summary>
public sealed record LinkableApplication(Guid Id, string Label, string EventText);
