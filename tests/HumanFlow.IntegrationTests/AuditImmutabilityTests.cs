using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.IntegrationTests;

/// <summary>
/// La auditoría es evidencia ante un auditor externo: nadie puede modificarla ni borrarla,
/// y cada tenant ve solo la suya.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class AuditImmutabilityTests(SqlServerFixture sql)
{
    private static async Task InsertAsync(DbContext db, Guid id, Guid tenant)
        => await db.Database.ExecuteSqlAsync($"""
            INSERT INTO AuditEntries (Id, TenantId, OccurredAt, UserId, UserName, Action, EntityType, EntityId, EmployeeId, Summary, Changes)
            VALUES ({id}, {tenant}, SYSDATETIMEOFFSET(), NULL, 'Sistema', 'Updated', 'Employee', 'x', NULL, NULL, '[]')
            """);

    private async Task<Guid> SeedAsync(Guid tenant)
    {
        var id = Guid.NewGuid();
        await using var db = sql.NewContext(bypass: true);
        await InsertAsync(db, id, tenant);
        return id;
    }

    private static Task<int> CountAsync(DbContext db, Guid id)
        => db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM AuditEntries WHERE Id = {id}").SingleAsync();

    [Fact]
    public async Task audit_rows_cannot_be_updated()
    {
        var id = await SeedAsync(sql.TenantA);
        await using var db = sql.NewContext(bypass: true);

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            db.Database.ExecuteSqlAsync($"UPDATE AuditEntries SET UserName = 'x' WHERE Id = {id}"));

        Assert.Contains("La auditoría no se puede modificar", error.Message);
    }

    [Fact]
    public async Task audit_rows_cannot_be_deleted()
    {
        var id = await SeedAsync(sql.TenantA);
        await using var db = sql.NewContext(bypass: true);

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            db.Database.ExecuteSqlAsync($"DELETE FROM AuditEntries WHERE Id = {id}"));

        Assert.Contains("La auditoría no se puede modificar", error.Message);
        Assert.Equal(1, await CountAsync(db, id));
    }

    [Fact]
    public async Task audit_rows_are_isolated_by_tenant()
    {
        var id = await SeedAsync(sql.TenantA);

        await using (var other = sql.NewContext(sql.TenantB))
            Assert.Equal(0, await CountAsync(other, id));
        await using (var own = sql.NewContext(sql.TenantA))
            Assert.Equal(1, await CountAsync(own, id));
    }

    [Fact]
    public async Task a_session_without_tenant_can_insert_audit_rows()
    {
        // El login guarda sin tenant en la sesión SQL y su auditoría no puede fallar
        var id = Guid.NewGuid();
        await using (var login = sql.NewContext())
            await InsertAsync(login, id, sql.TenantA);

        await using var check = sql.NewContext(bypass: true);
        Assert.Equal(1, await CountAsync(check, id));
    }
}
