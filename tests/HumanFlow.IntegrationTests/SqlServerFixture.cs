using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HumanFlow.IntegrationTests;

/// <summary>
/// Base SQL Server real y descartable: se crea con un nombre único, se le aplican todas las migraciones
/// (incluida la política de Row-Level Security) y se borra al terminar.
/// El servidor sale de la variable HUMANFLOW_TEST_SQL; por defecto, LocalDB.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    public const string ServerVariable = "HUMANFLOW_TEST_SQL";

    public string ConnectionString { get; }

    public Guid TenantA { get; } = Guid.NewGuid();
    public Guid TenantB { get; } = Guid.NewGuid();

    public SqlServerFixture()
    {
        var server = Environment.GetEnvironmentVariable(ServerVariable);
        var builder = new SqlConnectionStringBuilder(string.IsNullOrWhiteSpace(server)
            ? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True"
            : server)
        {
            InitialCatalog = $"HumanFlow_IT_{Guid.NewGuid():N}",
            MultipleActiveResultSets = true
        };
        ConnectionString = builder.ConnectionString;
    }

    /// <summary>
    /// IdentityDbContext arma su modelo con las IdentityOptions de la app (Program.cs usa el esquema
    /// Version3, con passkeys); sin ellas el modelo no coincide con las migraciones.
    /// </summary>
    private static readonly IServiceProvider AppServices = new ServiceCollection()
        .Configure<IdentityOptions>(o => o.Stores.SchemaVersion = IdentitySchemaVersions.Version3)
        .BuildServiceProvider();

    /// <summary>Contexto como lo arma la app: SQL Server con el interceptor que informa el tenant a RLS.</summary>
    public ApplicationDbContext NewContext(Guid? tenant = null, bool bypass = false)
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(ConnectionString)
            .UseApplicationServiceProvider(AppServices)
            .AddInterceptors(new TenantSessionContextInterceptor())
            .Options);
        if (bypass) db.DisableTenantFilter();
        if (tenant is Guid t) db.SetTenant(t);
        return db;
    }

    /// <summary>Legajo de prueba con número único; <paramref name="marker"/> (el apellido) agrupa los de cada test.</summary>
    public static Employee NewEmployee(Guid tenant, string marker, string? number = null) =>
        new() { TenantId = tenant, EmployeeNumber = number ?? $"IT-{Guid.NewGuid():N}", FirstName = "Prueba", LastName = marker };

    /// <summary>Un apellido distinto por test, para contar solo sus filas en la base compartida.</summary>
    public static string NewMarker() => $"M{Guid.NewGuid():N}";

    /// <summary>Tenant nuevo, para tests que necesitan partir de cero (p. ej. sin contador de legajos).</summary>
    public async Task<Guid> CreateTenantAsync()
    {
        var id = Guid.NewGuid();
        await using var db = NewContext(bypass: true);
        db.Tenants.Add(new Tenant { Id = id, Name = $"Tenant {id:N}", Slug = $"t-{id:N}", CountryCode = "AR" });
        await db.SaveChangesAsync();
        return id;
    }

    public async Task InitializeAsync()
    {
        await using var db = NewContext(bypass: true);
        await db.Database.MigrateAsync();
        db.Tenants.AddRange(
            new Tenant { Id = TenantA, Name = "Tenant A", Slug = $"a-{TenantA:N}", CountryCode = "AR" },
            new Tenant { Id = TenantB, Name = "Tenant B", Slug = $"b-{TenantB:N}", CountryCode = "UY" });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = NewContext(bypass: true);
        await db.Database.EnsureDeletedAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}
