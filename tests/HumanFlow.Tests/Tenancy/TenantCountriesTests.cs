using HumanFlow.Domain.Tenancy;

namespace HumanFlow.Tests.Tenancy;

public class TenantCountriesTests
{
    [Fact]
    public void panama_and_saint_kitts_and_nevis_are_selectable()
    {
        Assert.Equal("Panamá", TenantCountries.NameOf("PA"));
        Assert.Equal("San Cristóbal y Nieves", TenantCountries.NameOf("KN"));
    }

    [Fact]
    public void countries_are_sorted_by_name()
    {
        var names = TenantCountries.All.Select(c => c.Name).ToList();
        Assert.Equal(names.OrderBy(n => n, StringComparer.Create(new System.Globalization.CultureInfo("es-AR"), false)).ToList(), names);
    }
}
