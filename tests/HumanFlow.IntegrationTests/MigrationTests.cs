using Microsoft.EntityFrameworkCore;

namespace HumanFlow.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class MigrationTests(SqlServerFixture sql)
{
    [Fact]
    public async Task every_migration_is_applied_to_a_new_database()
    {
        await using var db = sql.NewContext(bypass: true);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public void model_has_no_changes_missing_a_migration()
    {
        using var db = sql.NewContext(bypass: true);
        Assert.False(db.Database.HasPendingModelChanges(),
            "El modelo cambió sin migración: ejecute dotnet ef migrations add.");
    }

    /// <summary>
    /// Toda tabla con TenantId tiene que estar en la política rls.TenantIsolation, con el predicado de filtro
    /// y los cuatro de bloqueo. Protege contra una migración nueva que agrega una tabla y se olvida de RLS.
    /// </summary>
    [Fact]
    public async Task every_tenant_table_is_covered_by_row_level_security()
    {
        await using var db = sql.NewContext(bypass: true);
        var coverage = await db.Database.SqlQueryRaw<TableCoverage>("""
            SELECT t.name AS [Table],
                   (SELECT COUNT(*) FROM sys.security_predicates p
                      JOIN sys.security_policies sp ON sp.object_id = p.object_id
                     WHERE p.target_object_id = t.object_id AND p.predicate_type = 0 AND sp.name = 'TenantIsolation') AS Filters,
                   (SELECT COUNT(*) FROM sys.security_predicates p
                      JOIN sys.security_policies sp ON sp.object_id = p.object_id
                     WHERE p.target_object_id = t.object_id AND p.predicate_type = 1 AND sp.name = 'TenantIsolation') AS Blocks
            FROM sys.tables t
            WHERE EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = t.object_id AND c.name = 'TenantId')
            """).ToListAsync();

        Assert.NotEmpty(coverage);
        var missing = coverage
            .Where(c => !WithoutRowLevelSecurity.ContainsKey(c.Table)
                        && (c.Filters != 1 || c.Blocks != (FilterOnly.ContainsKey(c.Table) ? 0 : 4)))
            .Select(c => $"{c.Table} (filtro {c.Filters}, bloqueo {c.Blocks})")
            .ToList();
        Assert.True(missing.Count == 0, "Tablas con TenantId sin RLS completo: " + string.Join(", ", missing));
    }

    /// <summary>Tablas con TenantId que a propósito quedan fuera de RLS, con el motivo.</summary>
    private static readonly Dictionary<string, string> WithoutRowLevelSecurity = new()
    {
        ["AspNetUsers"] = "el login busca al usuario antes de conocer su tenant",
        ["EmployeeNumberSequences"] = "contador del sistema; solo lo toca EmployeeNumbers.NextAsync, con el tenant como parámetro"
    };

    /// <summary>Tablas con filtro de lectura pero sin predicados de bloqueo, con el motivo.</summary>
    private static readonly Dictionary<string, string> FilterOnly = new()
    {
        ["AuditEntries"] = "el login guarda su auditoría sin tenant en la sesión; UPDATE/DELETE los impide el disparador TR_AuditEntries_Immutable"
    };

    private sealed record TableCoverage(string Table, int Filters, int Blocks);
}
