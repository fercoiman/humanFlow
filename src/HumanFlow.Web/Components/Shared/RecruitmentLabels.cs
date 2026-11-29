using HumanFlow.Domain.Recruitment;

namespace HumanFlow.Web.Components.Shared;

/// <summary>Etiquetas en español de reclutamiento, compartidas entre requisiciones y legajo.</summary>
public static class RecruitmentLabels
{
    public static string ApplicationStatus(JobApplicationStatus s) => s switch
    {
        JobApplicationStatus.New        => "Nuevo",
        JobApplicationStatus.Screening  => "Screening",
        JobApplicationStatus.Interview  => "Entrevista",
        JobApplicationStatus.Assessment => "Evaluación",
        JobApplicationStatus.Offer      => "Oferta",
        JobApplicationStatus.Hired      => "Contratado",
        JobApplicationStatus.Rejected   => "Rechazado",
        JobApplicationStatus.Withdrawn  => "Retirado",
        _                               => s.ToString()
    };

    public static string InterviewType(InterviewType t) => t switch
    {
        Domain.Recruitment.InterviewType.Phone     => "Telefónica",
        Domain.Recruitment.InterviewType.Video     => "Videoconferencia",
        Domain.Recruitment.InterviewType.InPerson  => "Presencial",
        Domain.Recruitment.InterviewType.Technical => "Técnica",
        Domain.Recruitment.InterviewType.Cultural  => "Cultural",
        _                                          => t.ToString()
    };

    public static string InterviewStatus(InterviewStatus s) => s switch
    {
        Domain.Recruitment.InterviewStatus.Scheduled => "Programada",
        Domain.Recruitment.InterviewStatus.Completed => "Completada",
        Domain.Recruitment.InterviewStatus.Cancelled => "Cancelada",
        Domain.Recruitment.InterviewStatus.NoShow    => "No presentó",
        _                                            => s.ToString()
    };
}
