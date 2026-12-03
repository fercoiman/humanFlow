using HumanFlow.Domain.Employees;

namespace HumanFlow.Web.Components.Pages.Employees;

/// <summary>Textos en español de los enums del legajo, compartidos por la página y sus pestañas.</summary>
public static class EmployeeLabels
{
    public static string SalaryReason(SalaryChangeReason r) => r switch
    {
        SalaryChangeReason.Ingreso      => "Ingreso",
        SalaryChangeReason.Paritaria    => "Paritaria",
        SalaryChangeReason.Promocion    => "Promoción",
        SalaryChangeReason.Revision     => "Revisión",
        SalaryChangeReason.CambioMoneda => "Cambio de moneda",
        SalaryChangeReason.Correccion   => "Corrección",
        _                               => r.ToString()
    };

    public static string SalaryRate(ExchangeRateType t) => t switch
    {
        ExchangeRateType.Oficial => "Oficial",
        ExchangeRateType.MEP     => "MEP",
        ExchangeRateType.Blue    => "Blue",
        ExchangeRateType.Otro    => "Otro",
        _                        => t.ToString()
    };

    public static string Relationship(ContactRelationship r) => r switch
    {
        ContactRelationship.Mother  => "Madre",
        ContactRelationship.Father  => "Padre",
        ContactRelationship.Spouse  => "Cónyuge",
        ContactRelationship.Child   => "Hijo/a",
        ContactRelationship.Sibling => "Hermano/a",
        ContactRelationship.Partner => "Pareja",
        ContactRelationship.Friend  => "Amigo/a",
        _                           => "Otro"
    };

    public static string RatingClass(ReviewRating r) => r switch
    {
        ReviewRating.BelowExpectations   => "hf-badge hf-badge-danger",
        ReviewRating.NeedsImprovement    => "hf-badge hf-badge-warning",
        ReviewRating.MeetsExpectations   => "hf-badge hf-badge-primary",
        ReviewRating.ExceedsExpectations => "hf-badge hf-badge-success",
        ReviewRating.Outstanding         => "hf-badge hf-badge-purple",
        _                                => "hf-badge hf-badge-neutral"
    };

    public static string Rating(ReviewRating r) => r switch
    {
        ReviewRating.BelowExpectations   => "Muy por debajo",
        ReviewRating.NeedsImprovement    => "Por debajo",
        ReviewRating.MeetsExpectations   => "Cumple",
        ReviewRating.ExceedsExpectations => "Supera",
        ReviewRating.Outstanding         => "Sobresaliente",
        _                                => r.ToString()
    };

    public static string ReviewStatusClass(ReviewStatus s) => s switch
    {
        ReviewStatus.Draft        => "hf-badge hf-badge-neutral",
        ReviewStatus.Completed    => "hf-badge hf-badge-primary",
        ReviewStatus.Acknowledged => "hf-badge hf-badge-success",
        _                         => "hf-badge hf-badge-neutral"
    };

    public static string ReviewStatusName(ReviewStatus s) => s switch
    {
        ReviewStatus.Draft        => "Borrador",
        ReviewStatus.Completed    => "Completada",
        ReviewStatus.Acknowledged => "Reconocida",
        _                         => s.ToString()
    };

    public static string MaritalStatusName(MaritalStatus? s) => s switch
    {
        MaritalStatus.Single              => "Soltero/a",
        MaritalStatus.Married             => "Casado/a",
        MaritalStatus.Divorced            => "Divorciado/a",
        MaritalStatus.Widowed             => "Viudo/a",
        MaritalStatus.DomesticPartnership => "Unión convivencial",
        _                                 => "—"
    };

    public static string PositionReason(PositionChangeReason r) => r switch
    {
        PositionChangeReason.Hire        => "Ingreso",
        PositionChangeReason.Promotion   => "Promoción",
        PositionChangeReason.Transfer    => "Traslado",
        PositionChangeReason.Demotion    => "Reclasificación",
        PositionChangeReason.Restructure => "Restructuración",
        PositionChangeReason.Return      => "Reincorporación",
        _                                => r.ToString()
    };
}
