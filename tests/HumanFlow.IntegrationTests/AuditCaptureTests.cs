using HumanFlow.Domain.Auditing;
using HumanFlow.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.IntegrationTests;

/// <summary>La auditoría en SQL Server real: con RLS activa y en la misma transacción que el cambio.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class AuditCaptureTests(SqlServerFixture sql)
{
    [Fact]
    public async Task login_without_tenant_session_is_audited_as_the_user()
    {
        var email = $"login-{Guid.NewGuid():N}@demo.test";
        var user = new ApplicationUser { UserName = email, Email = email, TenantId = sql.TenantA };
        await using (var setup = sql.NewContext(bypass: true))
        {
            setup.Users.Add(user);
            await setup.SaveChangesAsync();
        }

        // Como el login: sin tenant ni bypass en la sesión SQL
        await using (var login = sql.NewContext())
        {
            var stored = await login.Users.SingleAsync(u => u.Id == user.Id);
            stored.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(5);
            await login.SaveChangesAsync();
        }

        await using var check = sql.NewContext(bypass: true);
        var entry = await check.AuditEntries.SingleAsync(a => a.EntityId == user.Id && a.Action == AuditAction.Updated);
        Assert.Equal(user.Id, entry.UserId);
        Assert.Equal(email, entry.UserName);
        Assert.Equal(sql.TenantA, entry.TenantId);
    }

    [Fact]
    public async Task change_and_audit_are_atomic()
    {
        var marker = SqlServerFixture.NewMarker();
        var number = $"IT-{Guid.NewGuid():N}";
        await using (var first = sql.NewContext(sql.TenantA))
        {
            first.Employees.Add(SqlServerFixture.NewEmployee(sql.TenantA, marker, number));
            await first.SaveChangesAsync();
        }

        var duplicate = SqlServerFixture.NewEmployee(sql.TenantA, marker, number);
        await using (var again = sql.NewContext(sql.TenantA))
        {
            again.Employees.Add(duplicate);
            await Assert.ThrowsAsync<DbUpdateException>(() => again.SaveChangesAsync());
        }

        await using var check = sql.NewContext(bypass: true);
        Assert.False(await check.AuditEntries.AnyAsync(a => a.EntityId == duplicate.Id.ToString()));
        Assert.Equal(1, await check.AuditEntries.CountAsync(a => a.Summary == $"{number} Prueba {marker}"));
    }
}
