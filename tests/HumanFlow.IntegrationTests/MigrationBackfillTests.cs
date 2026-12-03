using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HumanFlow.IntegrationTests;

/// <summary>
/// Migraciones que corrigen datos existentes tienen que funcionar también con
/// <c>dotnet ef database update</c>, que no informa tenant ni bypass: RLS oculta todas las filas.
/// </summary>
public sealed class MigrationBackfillTests : IAsyncLifetime
{
    private const string BeforeWorkLocations = "20261129180510_PhaseR_EmployeeImport";

    private readonly SqlServerFixture _sql = new(); // base propia: se migra por etapas

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _sql.DisposeAsync();

    [Fact]
    public async Task existing_holidays_take_their_tenant_country_even_without_rls_bypass()
    {
        var tenant = Guid.NewGuid();
        await using (var system = _sql.NewContext(bypass: true))
        {
            await system.GetService<IMigrator>().MigrateAsync(BeforeWorkLocations);
            await system.Database.ExecuteSqlAsync($"""
                INSERT INTO Tenants (Id, Name, Slug, Status, StorageMode, CountryCode, CreatedAt, IsDeleted)
                VALUES ({tenant}, 'Empresa UY', 'empresa-uy', 0, 0, 'UY', SYSDATETIMEOFFSET(), 0);
                INSERT INTO Holidays (Id, TenantId, Date, Name, Kind, IsDayOff, CreatedAt, IsDeleted)
                VALUES ({Guid.NewGuid()}, {tenant}, '2026-05-18', 'Batalla de Las Piedras', 0, 1, SYSDATETIMEOFFSET(), 0);
                """);
        }

        // Como la CLI: sin tenant ni bypass en la sesión
        await using (var cli = _sql.NewContext())
            await cli.Database.MigrateAsync();

        await using var check = _sql.NewContext(bypass: true);
        var country = await check.Holidays.Where(h => h.TenantId == tenant).Select(h => h.CountryCode).SingleAsync();
        Assert.Equal("UY", country);
    }
}
