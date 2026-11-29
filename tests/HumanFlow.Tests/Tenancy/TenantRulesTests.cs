using HumanFlow.Domain.Tenancy;

namespace HumanFlow.Tests.Tenancy;

public sealed class TenantRulesTests
{
    [Theory]
    [InlineData("demo")]
    [InlineData("mi-empresa")]
    [InlineData("acme-2026")]
    public void valid_slugs_pass(string slug) => Assert.Null(TenantRules.ValidateSlug(slug));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("Mi-Empresa")]
    [InlineData("mi empresa")]
    [InlineData("mi--empresa")]
    [InlineData("-empresa")]
    [InlineData("empresa-")]
    [InlineData("compañía")]
    public void invalid_slugs_fail(string? slug) => Assert.NotNull(TenantRules.ValidateSlug(slug));

    [Theory]
    [InlineData("Compañía Ñandú S.A.", "compania-nandu-s-a")]
    [InlineData("  Acme   Corp  ", "acme-corp")]
    [InlineData("Técnico & Asociados", "tecnico-asociados")]
    public void slug_is_suggested_from_name(string name, string expected)
        => Assert.Equal(expected, TenantRules.SuggestSlug(name));

    [Fact]
    public void only_active_tenants_allow_user_access()
    {
        Assert.True(TenantRules.AllowsUserAccess(TenantStatus.Active));
        Assert.False(TenantRules.AllowsUserAccess(TenantStatus.Suspended));
        Assert.False(TenantRules.AllowsUserAccess(TenantStatus.Archived));
        Assert.False(TenantRules.AllowsUserAccess(TenantStatus.Provisioning));
    }
}
