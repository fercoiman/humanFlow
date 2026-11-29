using HumanFlow.Domain.Security;

namespace HumanFlow.Tests.Security;

public sealed class PermissionsTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private static UserActor Regular => new("u1", Tenant, IsGlobalAdmin: false, IsTenantAdmin: false);
    private static HashSet<string> Set(params string[] keys) => [.. keys];

    [Fact]
    public void admins_have_every_permission()
    {
        var global = new UserActor("g", Tenant, IsGlobalAdmin: true, IsTenantAdmin: false);
        var tenant = new UserActor("t", Tenant, IsGlobalAdmin: false, IsTenantAdmin: true);
        foreach (var p in Permissions.All)
        {
            Assert.True(Permissions.Has(global, Set(), p.Key));
            Assert.True(Permissions.Has(tenant, Set(), p.Key));
        }
    }

    [Fact]
    public void regular_user_without_grants_has_nothing()
    {
        foreach (var p in Permissions.All)
            Assert.False(Permissions.Has(Regular, Set(), p.Key));
    }

    [Fact]
    public void granted_permission_is_allowed()
        => Assert.True(Permissions.Has(Regular, Set(Permissions.ContactsRead), Permissions.ContactsRead));

    [Theory]
    [InlineData(Permissions.EmployeesManage, Permissions.EmployeesRead)]
    [InlineData(Permissions.LeavesManage, Permissions.EmployeesRead)]
    [InlineData(Permissions.CompensationManage, Permissions.CompensationRead)]
    [InlineData(Permissions.MasterDataManage, Permissions.MasterDataRead)]
    [InlineData(Permissions.RecruitmentManage, Permissions.RecruitmentRead)]
    public void manage_implies_read_of_its_module(string manage, string read)
        => Assert.True(Permissions.Has(Regular, Set(manage), read));

    [Fact]
    public void read_does_not_imply_manage()
        => Assert.False(Permissions.Has(Regular, Set(Permissions.EmployeesRead), Permissions.EmployeesManage));

    [Fact]
    public void employees_permissions_do_not_grant_compensation()
    {
        var granted = Set(Permissions.EmployeesManage, Permissions.LeavesManage);
        Assert.False(Permissions.Has(Regular, granted, Permissions.CompensationRead));
    }

    [Fact]
    public void catalog_keys_are_unique_and_known()
    {
        Assert.Equal(Permissions.All.Count, Permissions.All.Select(p => p.Key).Distinct().Count());
        Assert.True(Permissions.IsKnown(Permissions.MasterDataRead));
        Assert.False(Permissions.IsKnown("employees.create"));
    }
}
