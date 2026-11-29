using System.Text.RegularExpressions;

namespace HumanFlow.Domain.Tenancy;

public static class TenantRules
{
    private static readonly Regex SlugPattern = new(@"^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.None, TimeSpan.FromMilliseconds(100));

    /// <summary>Slug: 3 a 50 caracteres, minúsculas, números y guiones simples. Devuelve el error o null.</summary>
    public static string? ValidateSlug(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return "El identificador es obligatorio.";
        if (slug.Length is < 3 or > 50) return "El identificador debe tener entre 3 y 50 caracteres.";
        if (!SlugPattern.IsMatch(slug)) return "Use solo minúsculas, números y guiones (ej. mi-empresa).";
        return null;
    }

    /// <summary>Propone un slug a partir del nombre (sin acentos, en minúsculas, con guiones).</summary>
    public static string SuggestSlug(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var normalized = name.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var chars = normalized.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark);
        var ascii = new string(chars.ToArray());
        var slug = Regex.Replace(ascii, "[^a-z0-9]+", "-", RegexOptions.None, TimeSpan.FromMilliseconds(100)).Trim('-');
        return slug.Length > 50 ? slug[..50].Trim('-') : slug;
    }

    /// <summary>Los usuarios de un tenant solo pueden ingresar si está activo (el admin global no se ve afectado).</summary>
    public static bool AllowsUserAccess(TenantStatus status) => status == TenantStatus.Active;
}
