using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.IntegrationTests;

/// <summary>
/// Row-Level Security es la segunda barrera de aislamiento: aunque el código se saltee el filtro de EF
/// (IgnoreQueryFilters, SQL directo), SQL Server no devuelve ni deja escribir filas de otro tenant.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class RowLevelSecurityTests(SqlServerFixture sql)
{
    /// <summary>Dos legajos del tenant A y uno del B, con un apellido propio del test.</summary>
    private async Task<string> SeedAsync()
    {
        var marker = SqlServerFixture.NewMarker();
        await using var db = sql.NewContext(bypass: true);
        db.Employees.AddRange(
            SqlServerFixture.NewEmployee(sql.TenantA, marker),
            SqlServerFixture.NewEmployee(sql.TenantA, marker),
            SqlServerFixture.NewEmployee(sql.TenantB, marker));
        await db.SaveChangesAsync();
        return marker;
    }

    [Fact]
    public async Task tenant_sees_only_its_rows_even_ignoring_the_ef_filter()
    {
        var marker = await SeedAsync();
        await using var db = sql.NewContext(sql.TenantA);

        var rows = await db.Employees.IgnoreQueryFilters().Where(e => e.LastName == marker).ToListAsync();

        Assert.Equal(2, rows.Count);
        Assert.All(rows, e => Assert.Equal(sql.TenantA, e.TenantId));
    }

    [Fact]
    public async Task raw_sql_is_filtered_too()
    {
        var marker = await SeedAsync();
        await using var db = sql.NewContext(sql.TenantB);

        var count = await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM Employees WHERE LastName = {marker}")
            .SingleAsync();

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task without_tenant_nothing_is_visible()
    {
        var marker = await SeedAsync();
        await using var db = sql.NewContext();

        Assert.Empty(await db.Employees.IgnoreQueryFilters().Where(e => e.LastName == marker).ToListAsync());
    }

    [Fact]
    public async Task a_connection_without_session_context_sees_nothing()
    {
        // Como una consulta manual desde otra herramienta: sin HF_TenantId ni HF_Bypass.
        var marker = await SeedAsync();
        await using var connection = new SqlConnection(sql.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("SELECT COUNT(*) FROM Employees WHERE LastName = @m", connection);
        command.Parameters.AddWithValue("@m", marker);

        Assert.Equal(0, (int)(await command.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task system_bypass_sees_every_tenant()
    {
        var marker = await SeedAsync();
        await using var db = sql.NewContext(bypass: true);

        Assert.Equal(3, await db.Employees.CountAsync(e => e.LastName == marker));
    }

    [Fact]
    public async Task tenant_cannot_insert_rows_for_another_tenant()
    {
        var marker = SqlServerFixture.NewMarker();
        await using (var db = sql.NewContext(sql.TenantA))
        {
            db.Employees.Add(SqlServerFixture.NewEmployee(sql.TenantB, marker));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("block predicate", error.InnerException?.Message, StringComparison.OrdinalIgnoreCase);
        }

        await using var system = sql.NewContext(bypass: true);
        Assert.Equal(0, await system.Employees.CountAsync(e => e.LastName == marker));
    }

    [Fact]
    public async Task tenant_cannot_update_or_delete_rows_of_another_tenant()
    {
        var marker = await SeedAsync();
        await using (var db = sql.NewContext(sql.TenantA))
        {
            var updated = await db.Database.ExecuteSqlAsync(
                $"UPDATE Employees SET FirstName = 'Hackeado' WHERE LastName = {marker} AND TenantId = {sql.TenantB}");
            var deleted = await db.Database.ExecuteSqlAsync(
                $"DELETE FROM Employees WHERE LastName = {marker} AND TenantId = {sql.TenantB}");
            Assert.Equal(0, updated);
            Assert.Equal(0, deleted);
        }

        await using var system = sql.NewContext(bypass: true);
        var other = await system.Employees.SingleAsync(e => e.LastName == marker && e.TenantId == sql.TenantB);
        Assert.Equal("Prueba", other.FirstName);
    }

    [Fact]
    public async Task tenant_cannot_move_its_rows_to_another_tenant()
    {
        var marker = await SeedAsync();
        await using var db = sql.NewContext(sql.TenantA);

        var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE Employees SET TenantId = {sql.TenantB} WHERE LastName = {marker}"));

        Assert.Contains("block predicate", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
