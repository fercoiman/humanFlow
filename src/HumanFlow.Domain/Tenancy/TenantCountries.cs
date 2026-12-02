namespace HumanFlow.Domain.Tenancy;

/// <summary>País del tenant (ISO 3166-1 alfa-2): define qué legislación laboral se aplica.</summary>
public static class TenantCountries
{
    public static readonly IReadOnlyList<(string Code, string Name)> All =
    [
        ("AR", "Argentina"),
        ("BO", "Bolivia"),
        ("BR", "Brasil"),
        ("CL", "Chile"),
        ("CO", "Colombia"),
        ("ES", "España"),
        ("US", "Estados Unidos"),
        ("MX", "México"),
        ("PA", "Panamá"),
        ("PY", "Paraguay"),
        ("PE", "Perú"),
        ("KN", "San Cristóbal y Nieves"),
        ("UY", "Uruguay")
    ];

    public static string NameOf(string? code)
        => All.FirstOrDefault(c => c.Code == code).Name ?? code ?? "—";
}
