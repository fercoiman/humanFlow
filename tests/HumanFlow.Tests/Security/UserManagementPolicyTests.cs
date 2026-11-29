using HumanFlow.Domain.Security;

namespace HumanFlow.Tests.Security;

public sealed class UserManagementPolicyTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    private static UserActor GlobalAdmin(string id = "g1") => new(id, TenantA, IsGlobalAdmin: true, IsTenantAdmin: false);
    private static UserActor TenantAdmin(string id = "t1", Guid? tenant = null) => new(id, tenant ?? TenantA, IsGlobalAdmin: false, IsTenantAdmin: true);
    private static UserActor RegularUser(string id = "u1") => new(id, TenantA, IsGlobalAdmin: false, IsTenantAdmin: false);

    private static ManagedUser Target(string id = "x1", Guid? tenant = null, bool globalAdmin = false, bool tenantAdmin = false)
        => new(id, tenant ?? TenantA, globalAdmin, tenantAdmin, IsArchived: false);

    // ── Acceso a la pantalla ─────────────────────────────────────────

    [Fact]
    public void global_and_tenant_admins_can_access_users_admin()
    {
        Assert.True(UserManagementPolicy.CanAccessUsersAdmin(GlobalAdmin()));
        Assert.True(UserManagementPolicy.CanAccessUsersAdmin(TenantAdmin()));
    }

    [Fact]
    public void regular_user_cannot_access_users_admin()
    {
        Assert.False(UserManagementPolicy.CanAccessUsersAdmin(RegularUser()));
    }

    // ── Visibilidad / gestión ────────────────────────────────────────

    [Fact]
    public void global_admin_can_manage_users_of_any_tenant()
    {
        Assert.True(UserManagementPolicy.CanManage(GlobalAdmin(), Target(tenant: TenantB)));
        Assert.True(UserManagementPolicy.CanManage(GlobalAdmin(), Target(globalAdmin: true)));
    }

    [Fact]
    public void tenant_admin_can_manage_only_own_tenant()
    {
        Assert.True(UserManagementPolicy.CanManage(TenantAdmin(), Target(tenant: TenantA)));
        Assert.False(UserManagementPolicy.CanManage(TenantAdmin(), Target(tenant: TenantB)));
    }

    [Fact]
    public void tenant_admin_cannot_manage_global_admins_even_in_own_tenant()
    {
        Assert.False(UserManagementPolicy.CanManage(TenantAdmin(), Target(tenant: TenantA, globalAdmin: true)));
    }

    [Fact]
    public void regular_user_cannot_manage_anyone()
    {
        Assert.False(UserManagementPolicy.CanManage(RegularUser(), Target()));
    }

    [Fact]
    public void tenant_admin_can_create_only_in_own_tenant()
    {
        Assert.True(UserManagementPolicy.CanCreateIn(TenantAdmin(), TenantA));
        Assert.False(UserManagementPolicy.CanCreateIn(TenantAdmin(), TenantB));
        Assert.True(UserManagementPolicy.CanCreateIn(GlobalAdmin(), TenantB));
        Assert.False(UserManagementPolicy.CanCreateIn(RegularUser(), TenantA));
    }

    [Fact]
    public void only_global_admin_can_grant_global_admin()
    {
        Assert.True(UserManagementPolicy.CanGrantGlobalAdmin(GlobalAdmin()));
        Assert.False(UserManagementPolicy.CanGrantGlobalAdmin(TenantAdmin()));
    }

    // ── Validación de cambios ────────────────────────────────────────

    [Fact]
    public void cannot_archive_self()
    {
        var actor = TenantAdmin("t1");
        var error = UserManagementPolicy.ValidateChange(actor, Target("t1", tenantAdmin: true),
            new UserChange(WillBeTenantAdmin: true, WillBeGlobalAdmin: false, WillBeArchived: true), otherActiveTenantAdmins: 3);
        Assert.NotNull(error);
    }

    [Fact]
    public void tenant_admin_cannot_remove_own_admin_role()
    {
        var actor = TenantAdmin("t1");
        var error = UserManagementPolicy.ValidateChange(actor, Target("t1", tenantAdmin: true),
            new UserChange(WillBeTenantAdmin: false, WillBeGlobalAdmin: false, WillBeArchived: false), otherActiveTenantAdmins: 3);
        Assert.NotNull(error);
    }

    [Fact]
    public void global_admin_cannot_remove_own_global_admin_flag()
    {
        var actor = GlobalAdmin("g1");
        var error = UserManagementPolicy.ValidateChange(actor, Target("g1", globalAdmin: true),
            new UserChange(WillBeTenantAdmin: false, WillBeGlobalAdmin: false, WillBeArchived: false), otherActiveTenantAdmins: 0);
        Assert.NotNull(error);
    }

    [Fact]
    public void cannot_archive_last_active_tenant_admin()
    {
        var error = UserManagementPolicy.ValidateChange(GlobalAdmin(), Target("t9", tenantAdmin: true),
            new UserChange(WillBeTenantAdmin: true, WillBeGlobalAdmin: false, WillBeArchived: true), otherActiveTenantAdmins: 0);
        Assert.NotNull(error);
    }

    [Fact]
    public void cannot_remove_admin_role_from_last_active_tenant_admin()
    {
        var error = UserManagementPolicy.ValidateChange(GlobalAdmin(), Target("t9", tenantAdmin: true),
            new UserChange(WillBeTenantAdmin: false, WillBeGlobalAdmin: false, WillBeArchived: false), otherActiveTenantAdmins: 0);
        Assert.NotNull(error);
    }

    [Fact]
    public void can_archive_tenant_admin_when_another_admin_remains()
    {
        var error = UserManagementPolicy.ValidateChange(TenantAdmin("t1"), Target("t2", tenantAdmin: true),
            new UserChange(WillBeTenantAdmin: true, WillBeGlobalAdmin: false, WillBeArchived: true), otherActiveTenantAdmins: 1);
        Assert.Null(error);
    }

    [Fact]
    public void tenant_admin_cannot_grant_global_admin_in_change()
    {
        var error = UserManagementPolicy.ValidateChange(TenantAdmin("t1"), Target("u5"),
            new UserChange(WillBeTenantAdmin: false, WillBeGlobalAdmin: true, WillBeArchived: false), otherActiveTenantAdmins: 1);
        Assert.NotNull(error);
    }

    [Fact]
    public void change_outside_scope_is_rejected()
    {
        var error = UserManagementPolicy.ValidateChange(TenantAdmin("t1"), Target("u5", tenant: TenantB),
            new UserChange(WillBeTenantAdmin: false, WillBeGlobalAdmin: false, WillBeArchived: false), otherActiveTenantAdmins: 1);
        Assert.NotNull(error);
    }

    [Fact]
    public void ordinary_edit_by_tenant_admin_is_allowed()
    {
        var error = UserManagementPolicy.ValidateChange(TenantAdmin("t1"), Target("u5"),
            new UserChange(WillBeTenantAdmin: false, WillBeGlobalAdmin: false, WillBeArchived: false), otherActiveTenantAdmins: 0);
        Assert.Null(error);
    }
}
