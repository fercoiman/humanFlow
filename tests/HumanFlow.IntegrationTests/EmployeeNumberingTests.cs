using HumanFlow.Web.Data;

namespace HumanFlow.IntegrationTests;

/// <summary>EmployeeNumbers.NextAsync usa SQL propio de SQL Server (UPDLOCK, OUTPUT): solo se prueba en una base real.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class EmployeeNumberingTests(SqlServerFixture sql)
{
    private async Task<string> NextAsync(Guid tenant)
    {
        await using var db = sql.NewContext(tenant);
        return await EmployeeNumbers.NextAsync(db, tenant);
    }

    private static int Number(string employeeNumber) => int.Parse(employeeNumber["EMP-".Length..]);

    [Fact]
    public async Task first_number_of_a_new_tenant_is_EMP_0001_and_then_consecutive()
    {
        var tenant = await sql.CreateTenantAsync();

        Assert.Equal("EMP-0001", await NextAsync(tenant));
        Assert.Equal("EMP-0002", await NextAsync(tenant));
    }

    [Fact]
    public async Task counter_starts_after_the_highest_existing_number()
    {
        // Tenant con legajos de antes del contador (o importados): sigue desde el mayor EMP-nnnn.
        var tenant = await sql.CreateTenantAsync();
        await using (var db = sql.NewContext(bypass: true))
        {
            db.Employees.AddRange(
                SqlServerFixture.NewEmployee(tenant, "Previo", "EMP-0007"),
                SqlServerFixture.NewEmployee(tenant, "Previo", "EMP-0041"),
                SqlServerFixture.NewEmployee(tenant, "Previo", "LEG-9999"));
            await db.SaveChangesAsync();
        }

        Assert.Equal("EMP-0042", await NextAsync(tenant));
    }

    [Fact]
    public async Task each_tenant_has_its_own_counter()
    {
        var a = await sql.CreateTenantAsync();
        var b = await sql.CreateTenantAsync();

        await NextAsync(a);
        await NextAsync(a);

        Assert.Equal("EMP-0001", await NextAsync(b));
        Assert.Equal("EMP-0003", await NextAsync(a));
    }

    [Fact]
    public async Task concurrent_requests_never_get_the_same_number()
    {
        var tenant = await sql.CreateTenantAsync();

        var numbers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => NextAsync(tenant))));

        Assert.Equal(20, numbers.Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 20), numbers.Select(Number).Order());
    }
}
