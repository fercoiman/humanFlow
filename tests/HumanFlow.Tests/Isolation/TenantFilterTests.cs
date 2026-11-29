using HumanFlow.Domain.Employees;
using HumanFlow.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Isolation;

public sealed class TenantFilterTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    private static ApplicationDbContext NewContext(string dbName)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(dbName).Options);

    private static string Seed()
    {
        var name = Guid.NewGuid().ToString();
        using var db = NewContext(name);
        db.DisableTenantFilter();
        db.Employees.AddRange(
            new Employee { TenantId = TenantA, EmployeeNumber = "EMP-0001", FirstName = "Ana", LastName = "A" },
            new Employee { TenantId = TenantA, EmployeeNumber = "EMP-0002", FirstName = "Beto", LastName = "A" },
            new Employee { TenantId = TenantB, EmployeeNumber = "EMP-0001", FirstName = "Carla", LastName = "B" });
        db.SaveChanges();
        return name;
    }

    [Fact]
    public void without_tenant_nothing_is_visible()
    {
        using var db = NewContext(Seed());
        Assert.Empty(db.Employees.ToList());
    }

    [Fact]
    public void tenant_sees_only_its_own_rows()
    {
        using var db = NewContext(Seed());
        db.SetTenant(TenantA);
        Assert.All(db.Employees.ToList(), e => Assert.Equal(TenantA, e.TenantId));
        Assert.Equal(2, db.Employees.Count());

        db.SetTenant(TenantB);
        Assert.Equal("Carla", Assert.Single(db.Employees.ToList()).FirstName);
    }

    [Fact]
    public void explicit_filter_on_other_tenant_returns_nothing()
    {
        using var db = NewContext(Seed());
        db.SetTenant(TenantA);
        Assert.Empty(db.Employees.Where(e => e.TenantId == TenantB).ToList());
    }

    [Fact]
    public void disabled_filter_sees_every_tenant()
    {
        using var db = NewContext(Seed());
        db.DisableTenantFilter();
        Assert.Equal(3, db.Employees.Count());
    }

    [Fact]
    public void bypass_is_scoped_and_restores_previous_state()
    {
        using var db = NewContext(Seed());
        db.SetTenant(TenantA);
        using (db.BypassTenantFilter())
            Assert.Equal(3, db.Employees.Count());
        Assert.Equal(2, db.Employees.Count());
        Assert.False(db.TenantFilterDisabled);
    }

    [Fact]
    public void set_tenant_turns_off_a_previous_bypass()
    {
        using var db = NewContext(Seed());
        db.DisableTenantFilter();
        db.SetTenant(TenantB);
        Assert.Equal(1, db.Employees.Count());
    }
}
