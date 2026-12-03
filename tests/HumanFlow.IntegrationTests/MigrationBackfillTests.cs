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

    private const string BeforeSalaryCurrency = "20261203170422_PhaseU_MultipleTerminations";

    [Fact]
    public async Task existing_salaries_keep_their_currency_after_migration()
    {
        var tenant = Guid.NewGuid();
        var employee = Guid.NewGuid();
        var inDollars = Guid.NewGuid();
        var inPesos = Guid.NewGuid();
        await using (var system = _sql.NewContext(bypass: true))
        {
            await system.GetService<IMigrator>().MigrateAsync(BeforeSalaryCurrency);
            await system.Database.ExecuteSqlAsync($"""
                INSERT INTO Tenants (Id, Name, Slug, Status, StorageMode, CountryCode, CreatedAt, IsDeleted)
                VALUES ({tenant}, 'Empresa AR', 'empresa-ar', 0, 0, 'AR', SYSDATETIMEOFFSET(), 0);
                INSERT INTO Employees (Id, TenantId, EmployeeNumber, FirstName, LastName, Status, HasFamilyDependents, CreatedAt, IsDeleted)
                VALUES ({employee}, {tenant}, 'EMP-1', 'Ana', 'Paz', 2, 0, SYSDATETIMEOFFSET(), 0);
                INSERT INTO SalaryHistories (Id, TenantId, EmployeeId, EffectiveDate, IsUSD, GrossAmount, ExchangeRateType, ExchangeRate,
                                             GrossAmountARS, GrossAmountUSD, ChangeReason, CreatedAt, IsDeleted)
                VALUES ({inDollars}, {tenant}, {employee}, '2025-01-01', 1, 2000, 1, 1000, 2000000, 2000, 1, SYSDATETIMEOFFSET(), 0),
                       ({inPesos}, {tenant}, {employee}, '2026-01-01', 0, 1500000, 1, 1000, 1500000, 1500, 2, SYSDATETIMEOFFSET(), 0);
                """);
        }

        // Como la CLI: sin tenant ni bypass en la sesión
        await using (var cli = _sql.NewContext())
            await cli.Database.MigrateAsync();

        await using var check = _sql.NewContext(bypass: true);
        var salaries = await check.SalaryHistories.Where(s => s.TenantId == tenant).ToDictionaryAsync(s => s.Id);
        Assert.Equal(HumanFlow.Domain.Employees.Currency.USD, salaries[inDollars].Currency);
        Assert.Equal(2_000_000m, salaries[inDollars].GrossAmountLocal);
        Assert.Equal(HumanFlow.Domain.Employees.Currency.ARS, salaries[inPesos].Currency);
        Assert.Equal(1_500_000m, salaries[inPesos].GrossAmountLocal);
        Assert.All(salaries.Values, s => Assert.Equal(HumanFlow.Domain.Employees.Currency.ARS, s.LocalCurrency));
    }

    [Fact]
    public async Task salary_currency_rollback_refuses_to_turn_uyu_into_ars()
    {
        var tenant = Guid.NewGuid();
        var employee = Guid.NewGuid();
        await using (var system = _sql.NewContext(bypass: true))
        {
            await system.Database.MigrateAsync();
            await system.Database.ExecuteSqlAsync($"""
                INSERT INTO Tenants (Id, Name, Slug, Status, StorageMode, CountryCode, CreatedAt, IsDeleted)
                VALUES ({tenant}, 'Empresa UY', 'empresa-uy', 0, 0, 'UY', SYSDATETIMEOFFSET(), 0);
                INSERT INTO Employees (Id, TenantId, EmployeeNumber, FirstName, LastName, Status, HasFamilyDependents, CreatedAt, IsDeleted)
                VALUES ({employee}, {tenant}, 'EMP-1', 'Ana', 'Paz', 2, 0, SYSDATETIMEOFFSET(), 0);
                INSERT INTO SalaryHistories (Id, TenantId, EmployeeId, EffectiveDate, Currency, LocalCurrency, GrossAmount, ExchangeRateType, ExchangeRate,
                                             GrossAmountLocal, GrossAmountUSD, ChangeReason, CreatedAt, IsDeleted)
                VALUES ({Guid.NewGuid()}, {tenant}, {employee}, '2026-01-01', 3, 3, 80000, 1, 40, 80000, 2000, 1, SYSDATETIMEOFFSET(), 0);
                """);
        }

        await using var cli = _sql.NewContext();
        var error = await Assert.ThrowsAnyAsync<Exception>(() => cli.GetService<IMigrator>().MigrateAsync(BeforeSalaryCurrency));
        Assert.Contains("moneda local distinta de ARS", error.ToString());
    }
}
