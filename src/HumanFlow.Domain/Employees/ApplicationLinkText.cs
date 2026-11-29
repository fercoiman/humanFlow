namespace HumanFlow.Domain.Employees;

/// <summary>Textos de los eventos de vinculación entre postulaciones y legajos, iguales desde reclutamiento y desde el legajo.</summary>
public static class ApplicationLinkText
{
    public const string LinkedTitle   = "Postulación vinculada al legajo";
    public const string UnlinkedTitle = "Postulación desvinculada del legajo";

    /// <summary>"Nombre Apellido — REQ-002 Título de la búsqueda".</summary>
    public static string Describe(string candidateName, string requisitionNumber, string requisitionTitle)
        => $"{candidateName.Trim()} — {requisitionNumber} {requisitionTitle}".Trim();
}
