using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using HumanFlow.Domain.Auditing;
using HumanFlow.Domain.Common;
using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HumanFlow.Web.Data.Auditing;

/// <summary>Un campo cambiado: valor anterior y nuevo, como texto invariante.</summary>
public sealed record AuditChange(string Field, string? Old, string? New)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    public static string Serialize(IEnumerable<AuditChange> changes) => JsonSerializer.Serialize(changes, Json);

    public static IReadOnlyList<AuditChange> Parse(string json)
        => string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<AuditChange>>(json, Json) ?? [];
}

/// <summary>Campos que no se registran y campos cuyo valor nunca se guarda.</summary>
public static class AuditFields
{
    public const string SecretValue = "(cambió)";

    /// <summary>Metadatos, ruido de Identity y datos que la entrada ya guarda en sus propias columnas.</summary>
    public static readonly IReadOnlySet<string> Ignored = new HashSet<string>
    {
        "Id", "TenantId", "IsDeleted",
        nameof(AuditableEntity.CreatedAt), nameof(AuditableEntity.CreatedByUserId),
        nameof(AuditableEntity.UpdatedAt), nameof(AuditableEntity.UpdatedByUserId),
        "ConcurrencyStamp", "AccessFailedCount", "NormalizedEmail", "NormalizedUserName"
    };

    public static readonly IReadOnlySet<string> Secret = new HashSet<string> { "PasswordHash", "SecurityStamp" };
}

/// <summary>
/// Registra en la misma transacción cada alta, modificación y baja de datos de HumanFlow, con el operador
/// y los valores anteriores y nuevos. Completa además "creado/modificado por" en las entidades auditables.
/// </summary>
public sealed class AuditInterceptor : SaveChangesInterceptor
{
    public static readonly AuditInterceptor Instance = new();

    public const string ImmutableMessage = "La auditoría no se puede modificar ni borrar.";

    private static readonly HashSet<Type> NotAudited = [typeof(AuditEntry), typeof(EmployeeEvent), typeof(EmployeeNumberSequence)];

    private AuditInterceptor() { }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is ApplicationDbContext db)
            Capture(db, ActorName(db));
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is ApplicationDbContext db)
            Capture(db, await ActorNameAsync(db, cancellationToken));
        return result;
    }

    // Nombre tal como está en la base antes de este guardado (si el operador se renombra ahora, queda el anterior)
    private static string? ActorName(ApplicationDbContext db)
        => db.ActorUserId is null ? null
            : db.Users.AsNoTracking().Where(u => u.Id == db.ActorUserId).Select(u => u.Email ?? u.UserName).FirstOrDefault();

    private static async Task<string?> ActorNameAsync(ApplicationDbContext db, CancellationToken ct)
        => db.ActorUserId is null ? null
            : await db.Users.AsNoTracking().Where(u => u.Id == db.ActorUserId).Select(u => u.Email ?? u.UserName).FirstOrDefaultAsync(ct);

    private static void Capture(ApplicationDbContext db, string? actorName)
    {
        db.ChangeTracker.DetectChanges();
        var now = DateTimeOffset.UtcNow;
        var audits = new List<AuditEntry>();

        foreach (var entry in db.ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is AuditEntry)
            {
                if (entry.State is EntityState.Modified or EntityState.Deleted)
                    throw new InvalidOperationException(ImmutableMessage);
                continue;
            }
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            Stamp(entry, db.ActorUserId, now);

            if (!IsAudited(entry.Metadata.ClrType)) continue;
            var audit = Build(entry, db, actorName, now);
            if (audit is not null) audits.Add(audit);
        }

        if (audits.Count > 0) db.AuditEntries.AddRange(audits);
    }

    private static void Stamp(EntityEntry entry, string? actor, DateTimeOffset now)
    {
        if (entry.Entity is not AuditableEntity auditable) return;
        if (entry.State == EntityState.Added)
            auditable.CreatedByUserId ??= actor;
        else if (entry.State == EntityState.Modified)
        {
            auditable.UpdatedAt = now;
            auditable.UpdatedByUserId = actor;
        }
    }

    private static bool IsAudited(Type type)
        => type.Namespace?.StartsWith("HumanFlow.", StringComparison.Ordinal) == true && !NotAudited.Contains(type);

    private static AuditEntry? Build(EntityEntry entry, ApplicationDbContext db, string? actorName, DateTimeOffset now)
    {
        AuditAction action;
        var changes = new List<AuditChange>();

        switch (entry.State)
        {
            case EntityState.Added:
                action = AuditAction.Created;
                foreach (var p in entry.Properties.Where(p => Recorded(p.Metadata.Name) && p.CurrentValue is not null))
                    changes.Add(new AuditChange(p.Metadata.Name, null, Value(p.Metadata.Name, p.CurrentValue)));
                break;

            case EntityState.Deleted:
                action = AuditAction.Deleted;
                foreach (var p in entry.Properties.Where(p => Recorded(p.Metadata.Name) && p.OriginalValue is not null))
                    changes.Add(new AuditChange(p.Metadata.Name, Value(p.Metadata.Name, p.OriginalValue), null));
                break;

            default:
                foreach (var p in entry.Properties.Where(p => p.IsModified && Recorded(p.Metadata.Name)
                                                              && !Equals(p.OriginalValue, p.CurrentValue)))
                    changes.Add(new AuditChange(p.Metadata.Name, Value(p.Metadata.Name, p.OriginalValue), Value(p.Metadata.Name, p.CurrentValue)));

                var deleted = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "IsDeleted");
                if (deleted is not null && !Equals(deleted.OriginalValue, deleted.CurrentValue))
                    action = deleted.CurrentValue is true ? AuditAction.Deleted : AuditAction.Restored;
                else if (changes.Count > 0)
                    action = AuditAction.Updated;
                else
                    return null; // solo cambiaron campos que no se registran
                break;
        }

        var (userId, userName) = Actor(entry, db, actorName);
        return new AuditEntry
        {
            TenantId   = TenantOf(entry, db),
            OccurredAt = now,
            UserId     = userId,
            UserName   = Truncate(userName, 256) ?? AuditEntry.SystemUserName,
            Action     = action,
            EntityType = entry.Metadata.ClrType.Name,
            EntityId   = Truncate(string.Join("|", entry.Metadata.FindPrimaryKey()!.Properties
                             .Select(k => Format(entry.Property(k.Name).CurrentValue))), 100)!,
            EmployeeId = EmployeeOf(entry),
            Summary    = Truncate(SummaryOf(entry), 300),
            Changes    = AuditChange.Serialize(changes)
        };
    }

    private static bool Recorded(string field) => !AuditFields.Ignored.Contains(field);

    private static string? Value(string field, object? value)
        => AuditFields.Secret.Contains(field) ? (value is null ? null : AuditFields.SecretValue) : Format(value);

    /// <summary>Texto invariante: no depende de la cultura del servidor ni del usuario.</summary>
    public static string? Format(object? value) => value switch
    {
        null              => null,
        string s          => s,
        bool b            => b ? "true" : "false",
        DateOnly d        => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime dt       => dt.ToString("o", CultureInfo.InvariantCulture),
        DateTimeOffset o  => o.ToString("o", CultureInfo.InvariantCulture),
        Enum e            => e.ToString(),
        IFormattable f    => f.ToString(null, CultureInfo.InvariantCulture),
        _                 => value.ToString()
    };

    private static (string? Id, string? Name) Actor(EntityEntry entry, ApplicationDbContext db, string? actorName)
    {
        if (db.ActorUserId is not null) return (db.ActorUserId, actorName);
        // Páginas de cuenta (login, cambio de contraseña): el propio usuario, con el email que tenía
        if (entry.Entity is ApplicationUser user)
        {
            var email = entry.State == EntityState.Added ? user.Email : entry.Property(nameof(ApplicationUser.Email)).OriginalValue as string;
            return (user.Id, email ?? user.UserName);
        }
        return (null, null);
    }

    private static Guid TenantOf(EntityEntry entry, ApplicationDbContext db)
    {
        if (entry.Entity is Tenant tenant) return tenant.Id;
        var property = entry.Metadata.FindProperty("TenantId");
        if (property is not null && entry.Property("TenantId").CurrentValue is Guid id) return id;
        return db.TenantFilterId;
    }

    private static Guid? EmployeeOf(EntityEntry entry)
    {
        if (entry.Entity is Employee employee) return employee.Id;
        return entry.Metadata.FindProperty("EmployeeId") is not null ? entry.Property("EmployeeId").CurrentValue as Guid? : null;
    }

    private static string? SummaryOf(EntityEntry entry) => entry.Entity switch
    {
        Employee e        => $"{e.EmployeeNumber} {e.FirstName} {e.LastName}",
        ApplicationUser u => u.Email ?? u.UserName,
        _ => (entry.Metadata.FindProperty("Name") is not null ? entry.Property("Name").CurrentValue as string : null)
             ?? (entry.Metadata.FindProperty("Title") is not null ? entry.Property("Title").CurrentValue as string : null)
    };

    private static string? Truncate(string? text, int max) => text is null || text.Length <= max ? text : text[..max];
}
