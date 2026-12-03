using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using HumanFlow.Domain.Auditing;
using HumanFlow.Domain.Common;
using HumanFlow.Domain.Contacts;
using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Employees.Import;
using HumanFlow.Domain.Geography;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Recruitment;
using HumanFlow.Domain.Security;
using HumanFlow.Domain.Tenancy;

namespace HumanFlow.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<PermissionDefinition> PermissionDefinitions => Set<PermissionDefinition>();
    public DbSet<Role> HumanFlowRoles => Set<Role>();
    public DbSet<UserTenantRole> UserTenantRoles => Set<UserTenantRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<EmployeeNumberSequence> EmployeeNumberSequences => Set<EmployeeNumberSequence>();
    public DbSet<OrganizationUnit> OrganizationUnits => Set<OrganizationUnit>();
    public DbSet<JobPosition> JobPositions => Set<JobPosition>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeDocument> EmployeeDocuments => Set<EmployeeDocument>();
    public DbSet<EmployeeEvent> EmployeeEvents => Set<EmployeeEvent>();
    public DbSet<PositionHistory> PositionHistories => Set<PositionHistory>();
    public DbSet<EmployeeContact> EmployeeContacts => Set<EmployeeContact>();
    public DbSet<TerminationRecord> TerminationRecords => Set<TerminationRecord>();
    public DbSet<PerformanceReview> PerformanceReviews => Set<PerformanceReview>();
    public DbSet<JobRequisition> JobRequisitions => Set<JobRequisition>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<JobApplication> JobApplications => Set<JobApplication>();
    public DbSet<Interview> Interviews => Set<Interview>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Locality> Localities => Set<Locality>();
    public DbSet<SalaryHistory> SalaryHistories => Set<SalaryHistory>();
    public DbSet<EmployeeLeave> EmployeeLeaves => Set<EmployeeLeave>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<EmployeeImportBatch> EmployeeImportBatches => Set<EmployeeImportBatch>();
    public DbSet<WorkLocation> WorkLocations => Set<WorkLocation>();
    public DbSet<EmployeeWorkplace> EmployeeWorkplaces => Set<EmployeeWorkplace>();
    public DbSet<TenantLaborSettings> TenantLaborSettings => Set<TenantLaborSettings>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    // ── Aislamiento por tenant ─────────────────────────────────────────
    // Cerrado por defecto: sin tenant asignado (Guid.Empty) no se ve ninguna fila de entidades
    // ITenantScoped. Lo mismo aplica en SQL Server vía Row-Level Security (TenantSessionContextInterceptor).

    /// <summary>Tenant cuyas filas son visibles.</summary>
    public Guid TenantFilterId { get; private set; }

    /// <summary>Salteo del aislamiento: solo procesos de sistema y pantallas del administrador global.</summary>
    public bool TenantFilterDisabled { get; private set; }

    public void SetTenant(Guid tenantId)
    {
        TenantFilterId = tenantId;
        TenantFilterDisabled = false;
    }

    public void DisableTenantFilter() => TenantFilterDisabled = true;

    // ── Auditoría ──────────────────────────────────────────────────────

    /// <summary>Operador al que se atribuyen los cambios (null = proceso del sistema).</summary>
    public string? ActorUserId { get; private set; }

    public void SetActor(string? userId) => ActorUserId = userId;

    /// <summary>La auditoría va siempre: cualquier contexto (app, tests, herramientas) registra sus cambios.</summary>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.AddInterceptors(Auditing.AuditInterceptor.Instance);

    /// <summary>Saltea el aislamiento hasta liberar el resultado; restaura el estado anterior.</summary>
    public IDisposable BypassTenantFilter()
    {
        var previous = TenantFilterDisabled;
        TenantFilterDisabled = true;
        return new RestoreOnDispose(() => TenantFilterDisabled = previous);
    }

    private sealed class RestoreOnDispose(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder builder) where TEntity : class, ITenantScoped
        => builder.Entity<TEntity>().HasQueryFilter(e => TenantFilterDisabled || e.TenantId == TenantFilterId);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Tenant>(entity =>
        {
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.Property(x => x.Name).HasMaxLength(200);
            entity.Property(x => x.Slug).HasMaxLength(100);
            entity.Property(x => x.PrimaryDomain).HasMaxLength(255);
            entity.Property(x => x.CountryCode).HasMaxLength(2);
        });

        builder.Entity<PermissionDefinition>(entity =>
        {
            entity.HasIndex(x => x.Key).IsUnique();
            entity.Property(x => x.Key).HasMaxLength(150);
            entity.Property(x => x.DisplayName).HasMaxLength(200);
            entity.Property(x => x.Module).HasMaxLength(100);
        });

        builder.Entity<Role>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SystemKey }).IsUnique().HasFilter("[SystemKey] IS NOT NULL");
            entity.Property(x => x.Name).HasMaxLength(150);
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.SystemKey).HasMaxLength(50);
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Ignore(x => x.IsGlobalAdmin);
            entity.HasIndex(x => x.TenantId);
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId }).IsUnique().HasFilter("[EmployeeId] IS NOT NULL");
            entity.Property(x => x.DisplayName).HasMaxLength(200);
            entity.HasOne<Tenant>().WithMany()
                  .HasForeignKey(x => x.TenantId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany()
                  .HasForeignKey(x => x.EmployeeId).IsRequired(false)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Tenant>().WithMany()
                  .HasForeignKey(x => x.WorkingTenantId).IsRequired(false)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RolePermission>(entity =>
        {
            entity.HasKey(x => new { x.RoleId, x.PermissionKey });
            entity.Property(x => x.PermissionKey).HasMaxLength(100);
            entity.HasOne<Role>().WithMany()
                  .HasForeignKey(x => x.RoleId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TenantLaborSettings>(entity =>
        {
            entity.HasIndex(x => x.TenantId).IsUnique();
            entity.Property(x => x.ConventionName).HasMaxLength(200);
            entity.Property(x => x.SeveranceCap).HasPrecision(18, 2);
        });

        builder.Entity<EmployeeImportBatch>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.CreatedAt });
            entity.Property(x => x.FileName).HasMaxLength(260);
            entity.Property(x => x.ImportedBy).HasMaxLength(256);
        });

        builder.Entity<Holiday>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.CountryCode, x.StateName, x.Date }).IsUnique().HasFilter("[IsDeleted] = 0");
            entity.Property(x => x.Name).HasMaxLength(200);
            entity.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            entity.Property(x => x.StateName).HasMaxLength(100);
        });

        builder.Entity<AuditEntry>(entity =>
        {
            entity.Property(x => x.Action).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.UserId).HasMaxLength(450);
            entity.Property(x => x.UserName).HasMaxLength(256);
            entity.Property(x => x.EntityType).HasMaxLength(100);
            entity.Property(x => x.EntityId).HasMaxLength(100);
            entity.Property(x => x.Summary).HasMaxLength(300);
            entity.HasIndex(x => new { x.TenantId, x.OccurredAt });
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId });
            entity.HasIndex(x => new { x.TenantId, x.UserId });
        });

        builder.Entity<WorkLocation>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique().HasFilter("[IsDeleted] = 0");
            entity.Property(x => x.Name).HasMaxLength(150);
            entity.Property(x => x.Code).HasMaxLength(30);
            entity.Property(x => x.CountryCode).HasMaxLength(2);
            entity.Property(x => x.StateName).HasMaxLength(100);
            entity.Property(x => x.AddressStreet).HasMaxLength(250);
        });

        builder.Entity<EmployeeWorkplace>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId, x.StartDate });
            entity.Property(x => x.CountryCode).HasMaxLength(2);
            entity.Property(x => x.StateName).HasMaxLength(100);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.OverrideReason).HasMaxLength(1000);
            entity.HasOne<Employee>().WithMany()
                  .HasForeignKey(x => x.EmployeeId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WorkLocation>().WithMany()
                  .HasForeignKey(x => x.WorkLocationId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WorkLocation>().WithMany()
                  .HasForeignKey(x => x.HolidayLocationId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<EmployeeLeave>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId, x.StartDate });
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.ComplianceNote).HasMaxLength(2000);
            entity.HasOne<Employee>().WithMany()
                  .HasForeignKey(x => x.EmployeeId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<EmployeeNumberSequence>(entity =>
        {
            entity.HasKey(x => x.TenantId);
            entity.HasOne<Tenant>().WithMany()
                  .HasForeignKey(x => x.TenantId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UserTenantRole>(entity =>
        {
            entity.ToTable("UserTenantRoles");
            entity.HasKey(x => new { x.UserId, x.RoleId });
            entity.HasIndex(x => x.RoleId);
            entity.HasOne<ApplicationUser>().WithMany()
                  .HasForeignKey(x => x.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Role>().WithMany()
                  .HasForeignKey(x => x.RoleId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Country>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.IsoCode });
            entity.Property(x => x.Name).HasMaxLength(150);
            entity.Property(x => x.IsoCode).HasMaxLength(10);
        });

        builder.Entity<City>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.CountryId, x.Name });
            entity.Property(x => x.Name).HasMaxLength(150);
            entity.Property(x => x.StateName).HasMaxLength(150);
            entity.HasOne(x => x.Country).WithMany()
                  .HasForeignKey(x => x.CountryId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Locality>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.CityId, x.Name });
            entity.Property(x => x.Name).HasMaxLength(150);
            entity.Property(x => x.PostalCode).HasMaxLength(20);
            entity.HasOne(x => x.City).WithMany()
                  .HasForeignKey(x => x.CityId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Employee>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.EmployeeNumber }).IsUnique();
            entity.Property(x => x.EmployeeNumber).HasMaxLength(50);
            entity.Property(x => x.FirstName).HasMaxLength(150);
            entity.Property(x => x.LastName).HasMaxLength(150);
            entity.Property(x => x.Email).HasMaxLength(255);
            entity.Property(x => x.PersonalEmail).HasMaxLength(255);
            entity.Property(x => x.Phone).HasMaxLength(80);
            entity.Property(x => x.NationalId).HasMaxLength(50);
            entity.Property(x => x.TaxId).HasMaxLength(50);
            entity.Property(x => x.Nationality).HasMaxLength(100);
            entity.Property(x => x.AddressStreet).HasMaxLength(300);
            entity.Ignore(x => x.FullName);
            entity.Ignore(x => x.Initials);
            entity.Ignore(x => x.EffectiveSeniorityDate);
            entity.HasOne<Country>().WithMany()
                  .HasForeignKey(x => x.CountryId).IsRequired(false);
            entity.HasOne<City>().WithMany()
                  .HasForeignKey(x => x.CityId).IsRequired(false);
            entity.HasOne<Locality>().WithMany()
                  .HasForeignKey(x => x.LocalityId).IsRequired(false);
            entity.HasOne<Country>().WithMany()
                  .HasForeignKey(x => x.BirthCountryId).IsRequired(false);
            entity.HasOne<City>().WithMany()
                  .HasForeignKey(x => x.BirthCityId).IsRequired(false);
            entity.HasOne<Locality>().WithMany()
                  .HasForeignKey(x => x.BirthLocalityId).IsRequired(false);
        });

        builder.Entity<SalaryHistory>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId, x.EffectiveDate });
            entity.Property(x => x.GrossAmount).HasColumnType("decimal(18,2)");
            entity.Property(x => x.ExchangeRate).HasColumnType("decimal(18,4)");
            entity.Property(x => x.GrossAmountLocal).HasColumnType("decimal(18,2)");
            entity.Property(x => x.GrossAmountUSD).HasColumnType("decimal(18,2)");
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.HasOne<Employee>().WithMany()
                  .HasForeignKey(x => x.EmployeeId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PositionHistory>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId });
            entity.Property(x => x.Notes).HasMaxLength(1000);
        });

        builder.Entity<EmployeeContact>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId });
            entity.Property(x => x.FullName).HasMaxLength(200);
            entity.Property(x => x.Phone).HasMaxLength(80);
            entity.Property(x => x.Email).HasMaxLength(255);
            entity.Property(x => x.Notes).HasMaxLength(500);
        });

        builder.Entity<TerminationRecord>(entity =>
        {
            // Una baja por cada período de empleo: tras un reingreso puede haber otra
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId });
            entity.Property(x => x.Reason).HasMaxLength(1000);
            entity.Property(x => x.ExitInterviewNotes).HasMaxLength(2000);
            entity.Property(x => x.ComplianceNote).HasMaxLength(2000);
            entity.Property(x => x.SeveranceTotalArs).HasPrecision(18, 2);
            entity.Property(x => x.SeveranceDetail).HasMaxLength(4000);
        });

        builder.Entity<Contact>(entity =>
        {
            entity.Property(x => x.DisplayName).HasMaxLength(200);
            entity.Property(x => x.OrganizationName).HasMaxLength(200);
            entity.Property(x => x.Email).HasMaxLength(255);
            entity.Property(x => x.Phone).HasMaxLength(80);
            entity.HasOne<Country>().WithMany()
                  .HasForeignKey(x => x.CountryId).IsRequired(false);
        });

        builder.Entity<PerformanceReview>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.EmployeeId });
            entity.HasIndex(x => new { x.EmployeeId, x.PeriodYear, x.PeriodType, x.PeriodNumber }).IsUnique();
            entity.Property(x => x.StrengthsNotes).HasMaxLength(2000);
            entity.Property(x => x.ImprovementNotes).HasMaxLength(2000);
            entity.Property(x => x.GoalsNotes).HasMaxLength(2000);
            entity.Property(x => x.AcknowledgementNotes).HasMaxLength(1000);
            entity.Ignore(x => x.PeriodLabel);
        });

        builder.Entity<JobRequisition>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.RequisitionNumber }).IsUnique();
            entity.Property(x => x.RequisitionNumber).HasMaxLength(50);
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.Property(x => x.Description).HasMaxLength(4000);
            entity.Property(x => x.Requirements).HasMaxLength(4000);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.SalaryMin).HasColumnType("decimal(18,2)");
            entity.Property(x => x.SalaryMax).HasColumnType("decimal(18,2)");
        });

        builder.Entity<Candidate>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.Email });
            entity.Property(x => x.FirstName).HasMaxLength(150);
            entity.Property(x => x.LastName).HasMaxLength(150);
            entity.Property(x => x.Email).HasMaxLength(255);
            entity.Property(x => x.Phone).HasMaxLength(80);
            entity.Property(x => x.LinkedInUrl).HasMaxLength(500);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Ignore(x => x.FullName);
            entity.Ignore(x => x.Initials);
        });

        builder.Entity<JobApplication>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.JobRequisitionId });
            entity.HasIndex(x => new { x.CandidateId, x.JobRequisitionId }).IsUnique();
            entity.Property(x => x.RejectionReason).HasMaxLength(500);
            entity.Property(x => x.Notes).HasMaxLength(1000);
        });

        builder.Entity<Interview>(entity =>
        {
            entity.HasIndex(x => new { x.TenantId, x.JobApplicationId });
            entity.Property(x => x.Feedback).HasMaxLength(2000);
            entity.Property(x => x.Notes).HasMaxLength(1000);
        });

        // Filtro global por tenant en todas las entidades ITenantScoped
        var apply = typeof(ApplicationDbContext).GetMethod(nameof(ApplyTenantFilter),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var type in builder.Model.GetEntityTypes().Select(e => e.ClrType)
                     .Where(c => typeof(ITenantScoped).IsAssignableFrom(c)).ToList())
            apply.MakeGenericMethod(type).Invoke(this, [builder]);
    }
}
