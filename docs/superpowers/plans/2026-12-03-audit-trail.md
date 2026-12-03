# Auditoría de operadores (Phase T) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Registrar en forma automática e inalterable quién cambió qué dato, cuándo y con qué valores, y mostrarlo a un rol Auditor con filtros y exportación a Excel.

**Architecture:** Un `SaveChangesInterceptor` siempre activo (registrado en `ApplicationDbContext.OnConfiguring`) agrega filas `AuditEntry` en el mismo `SaveChanges` que el cambio. Un disparador SQL impide UPDATE/DELETE sobre `AuditEntries`. Un servicio de consulta arma la vista legible y el .xlsx; la página `/audit` lo usa detrás del permiso `audit.read`.

**Tech Stack:** .NET 10, Blazor Server, EF Core 10 (SQL Server / InMemory en tests), ClosedXML 0.105, xUnit, bUnit 2.

**Spec:** `docs/superpowers/specs/2026-12-03-audit-trail-design.md`

## Global Constraints

- Todo texto de UI en español.
- Baja lógica siempre (`IsDeleted`); nunca `Remove()` sobre datos de negocio.
- Sin credenciales en código.
- Build Release con `-warnaserror:nullable`; suites: `tests/HumanFlow.Tests`, `tests/HumanFlow.IntegrationTests` (LocalDB), `tests/HumanFlow.ComponentTests`.
- Antes de compilar: `taskkill //F //IM HumanFlow.Web.exe`.
- Nada de push/merge sin confirmación del usuario.

## Rulings sobre la spec (decididos al planificar)

- **R1 — Rol Auditor existente.** `TenantSetup` ya crea "Auditor" con todos los permisos de lectura. Se mantiene (el auditor externo necesita ver legajos) y recibe `audit.read` por ser permiso de lectura. "Analista RRHH" (el operador) **excluye** `audit.read`. Tenants existentes: backfill en el arranque que agrega `audit.read` al rol de sistema "Auditor" si falta.
- **R2 — RLS de `AuditEntries` solo con FILTER.** El login (SSR estático) guarda sin tenant en la sesión SQL; un BLOCK AFTER INSERT haría fallar el login. UPDATE/DELETE los impide el disparador. `MigrationTests` agrega `AuditEntries` como excepción con ese motivo.
- **R3 — Entidades auditadas:** toda entidad cuyo tipo CLR esté en un namespace `HumanFlow.*` (incluye `ApplicationUser`, `UserTenantRole`, `RolePermission`), salvo `AuditEntry`, `EmployeeEvent`, `EmployeeNumberSequence`. Las tablas de Identity (namespace `Microsoft.*`) quedan fuera.
- **R4 — Nombre del operador:** el interceptor lo busca una vez por `SaveChanges` en `Users` (Email, si no UserName) a partir de `ApplicationDbContext.ActorUserId`.

## Review Focus

1. Login sin tenant en la sesión SQL (actualiza `AspNetUsers`) → debe guardar sin error y registrar la entrada a nombre del propio usuario. Test en Task 2 (integración).
2. Administrador global editando datos de otro tenant con bypass → la entrada lleva el tenant de la entidad, no el del admin. Test en Task 2.
3. Modificación donde solo cambian campos excluidos (contador de intentos de login, `UpdatedAt`) → no genera entrada. Test en Task 2.
4. Cultura es-AR (coma decimal) → los valores se guardan invariantes (`850000.50`, `2026-12-03`). Test en Task 2.
5. Operador renombrado/archivado después → la entrada conserva el nombre que tenía. Test en Task 2.

---

### Task 1: Tabla `AuditEntries` inalterable

**Files:**
- Create: `src/HumanFlow.Domain/Auditing/AuditEntry.cs`, `src/HumanFlow.Domain/Auditing/AuditAction.cs`
- Modify: `src/HumanFlow.Web/Data/ApplicationDbContext.cs` (DbSet, config, filtro por tenant)
- Create: migración `PhaseT_AuditTrail` (tabla, índices, RLS solo FILTER, disparador)
- Modify: `tests/HumanFlow.IntegrationTests/MigrationTests.cs` (excepción R2)
- Create: `tests/HumanFlow.IntegrationTests/AuditImmutabilityTests.cs`

**Interfaces:**
- Produces: `enum AuditAction { Created, Updated, Deleted, Restored, Exported }` (guardado como string, máx. 20). `sealed class AuditEntry : Entity, ITenantScoped { Guid TenantId; DateTimeOffset OccurredAt; string? UserId (450); string UserName (256, "Sistema" si no hay actor); AuditAction Action; string EntityType (100); string EntityId (100); Guid? EmployeeId; string? Summary (300); string Changes (nvarchar(max), JSON) }`. `DbSet<AuditEntry> AuditEntries`. Índices `(TenantId, OccurredAt)`, `(TenantId, EmployeeId)`, `(TenantId, UserId)`.

- [ ] **Step 1: Tests de integración que fallan** en `AuditImmutabilityTests` (colección "SQL Server"):
  - `audit_rows_cannot_be_updated`: insertar fila con bypass por SQL; `UPDATE AuditEntries SET UserName='x'` → `SqlException` cuyo mensaje contiene `"La auditoría no se puede modificar"`.
  - `audit_rows_cannot_be_deleted`: ídem con `DELETE` → mismo mensaje.
  - `audit_rows_are_isolated_by_tenant`: fila de TenantA; contexto de TenantB no la ve; TenantA sí.
  - `a_session_without_tenant_can_insert_audit_rows`: contexto sin tenant ni bypass inserta una fila de TenantA sin error.
- [ ] **Step 2:** `dotnet test tests/HumanFlow.IntegrationTests` → FAIL (no existe la tabla).
- [ ] **Step 3: Implementar** entidad, config (enum como string, longitudes, índices) y migración con `dotnet ef migrations add PhaseT_AuditTrail`. En `Up` agregar con `migrationBuilder.Sql`: `ALTER SECURITY POLICY rls.TenantIsolation ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.AuditEntries;` y el disparador:
  ```sql
  CREATE TRIGGER dbo.TR_AuditEntries_Immutable ON dbo.AuditEntries
  INSTEAD OF UPDATE, DELETE AS
  BEGIN
      THROW 51000, N'La auditoría no se puede modificar ni borrar.', 1;
  END
  ```
  `Down` quita disparador y predicado antes de la tabla. Agregar `AuditEntries` a las excepciones de `MigrationTests` (solo FILTER) con comentario de R2.
- [ ] **Step 4:** las 3 suites → PASS.
- [ ] **Step 5: Commit** `feat: immutable audit entries table (Phase T)`.

### Task 2: Captura automática (`AuditInterceptor`)

**Files:**
- Create: `src/HumanFlow.Web/Data/Auditing/AuditInterceptor.cs`
- Modify: `src/HumanFlow.Web/Data/ApplicationDbContext.cs` (`OnConfiguring` agrega `AuditInterceptor.Instance`; `ActorUserId`; `SetActor`)
- Modify: `src/HumanFlow.Web/Security/CurrentUserService.cs` (llama `db.SetActor(userId)` donde hoy llama `SetTenant`)
- Test: `tests/HumanFlow.Tests/Auditing/AuditInterceptorTests.cs`, `tests/HumanFlow.IntegrationTests/AuditCaptureTests.cs`

**Interfaces:**
- Consumes: `AuditEntry`, `AuditAction` (Task 1).
- Produces: `ApplicationDbContext.ActorUserId { get; }`, `void SetActor(string? userId)`. `AuditInterceptor.Instance` (singleton sin estado). `public sealed record AuditChange(string Field, string? Old, string? New)`; `Changes` = JSON de `List<AuditChange>` con `System.Text.Json` (camelCase: `field`, `old`, `new`). `public static class AuditFields { IReadOnlySet<string> Ignored; IReadOnlySet<string> Secret; const string SecretValue = "(cambió)"; }`.

Reglas (de la spec): `Created` lista todos los campos no nulos no ignorados con `Old = null`; `Updated` solo campos con valor distinto; `IsDeleted` false→true = `Deleted` (con `Changes` vacío), true→false = `Restored`; secretos `PasswordHash`, `SecurityStamp` → `"(cambió)"` en `Old` y `New`; ignorados `CreatedAt, CreatedByUserId, UpdatedAt, UpdatedByUserId, ConcurrencyStamp, AccessFailedCount, NormalizedEmail, NormalizedUserName`. Valores con `CultureInfo.InvariantCulture` (fechas `yyyy-MM-dd`, `DateTimeOffset` ISO 8601 "o", enums por nombre). Tenant: propiedad `TenantId` de la entidad; `Tenant` → su `Id`; si no tiene → `TenantFilterId` del contexto (puede ser `Guid.Empty`). Actor: `ActorUserId`; si es null y la entidad es `ApplicationUser`, su propio `Id`; si no, null con `UserName = "Sistema"`. `EmployeeId`: `Employee.Id` o propiedad `EmployeeId`. `Summary`: `Employee` → `"{EmployeeNumber} {FirstName} {LastName}"`; si tiene `Name` → Name; si tiene `Title` → Title; `ApplicationUser` → Email; si no, null. Además completa `CreatedAt/CreatedByUserId` (Added) y `UpdatedAt/UpdatedByUserId` (Modified) de `AuditableEntity`. Rechaza (`InvalidOperationException`, "La auditoría no se puede modificar ni borrar.") un `AuditEntry` en `Modified`/`Deleted`. Llamar `ChangeTracker.DetectChanges()` antes de recorrer.

- [ ] **Step 1: Tests unitarios que fallan** (InMemory, `new ApplicationDbContext(options)` ya trae el interceptor por `OnConfiguring`):
  - `creating_an_employee_records_created_with_values_and_actor`: `SetActor(user.Id)` (usuario `ana@demo.test` sembrado); alta → 1 entrada `Created`, `UserName == "ana@demo.test"`, `EmployeeId == e.Id`, `Summary == "EMP-1 Ana Paz"`, cambios contienen `("FirstName", null, "Ana")`; `e.CreatedByUserId == user.Id`.
  - `updating_records_only_changed_fields`: cambiar `LastName` → `Updated` con un solo cambio `("LastName","Paz","Pérez")`; `UpdatedByUserId == user.Id`.
  - `soft_delete_and_restore_are_recorded`: `IsDeleted=true` → `Deleted`; luego `false` → `Restored`.
  - `only_ignored_fields_changed_records_nothing` (Review Focus 3): cambiar solo `UpdatedAt` de un `Employee` y `AccessFailedCount` de un `ApplicationUser` → 0 entradas nuevas.
  - `password_hash_is_masked`: cambiar `PasswordHash` → cambio `("PasswordHash","(cambió)","(cambió)")`; el hash no aparece en `Changes`.
  - `values_are_culture_invariant` (Review Focus 4): con `CultureInfo.CurrentCulture = es-AR`, alta de `SalaryHistory` con monto `850000.50m` y fecha `2026-12-03` → el monto contiene `.` y no `,`; la fecha es `"2026-12-03"`.
  - `without_actor_the_system_is_recorded`: sin `SetActor` → `UserId == null`, `UserName == "Sistema"`.
  - `admin_bypass_records_the_entity_tenant` (Review Focus 2): contexto con `DisableTenantFilter()`, alta de entidad de TenantB → `entry.TenantId == TenantB`.
  - `operator_name_is_kept_after_rename` (Review Focus 5): guardar con actor, luego cambiar el Email del usuario → la entrada anterior conserva el email viejo.
  - `excluded_entities_are_not_audited`: alta de `EmployeeEvent` → sin entrada de tipo `EmployeeEvent`.
  - `audit_entries_cannot_be_modified_through_ef`: modificar un `AuditEntry` y guardar → `InvalidOperationException`.
- [ ] **Step 2:** `dotnet test tests/HumanFlow.Tests --filter Auditing` → FAIL.
- [ ] **Step 3:** Implementar interceptor, `SetActor`, `OnConfiguring`, llamada en `CurrentUserService`.
- [ ] **Step 4: Test de integración** `AuditCaptureTests`:
  - `login_without_tenant_session_is_audited_as_the_user` (Review Focus 1): contexto sin tenant ni bypass, cargar el usuario de TenantA, cambiar `LockoutEnd`, guardar → sin excepción; con bypass, existe entrada `Updated` de `ApplicationUser` con `UserId == user.Id` y `TenantId == TenantA`.
  - `change_and_audit_are_atomic`: guardar un cambio que viole un índice único → ni el cambio ni su entrada quedan.
- [ ] **Step 5:** las 3 suites completas → PASS (los tests existentes no deben romperse).
- [ ] **Step 6: Commit** `feat: automatic audit capture on save`.

### Task 3: Permiso `audit.read` y rol Auditor

**Files:**
- Modify: `src/HumanFlow.Domain/Security/Permissions.cs`, `src/HumanFlow.Web/Security/AdminAuthorization.cs` (`Policies.AuditRead`; registrar la política igual que las demás `perm:`), `src/HumanFlow.Web/Data/TenantSetup.cs`, `src/HumanFlow.Web/Data/StartupInitializer.cs`
- Test: `tests/HumanFlow.Tests/Security/PermissionsTests.cs`, `tests/HumanFlow.Tests/Tenancy/` (test de roles base)

**Interfaces:**
- Produces: `Permissions.AuditRead = "audit.read"`, entrada `new(AuditRead, "Auditoría", "Ver auditoría", false)`. `Policies.AuditRead = "perm:audit.read"`. `TenantSetup.EnsureAuditorCanReadAuditAsync(ApplicationDbContext db)` (idempotente, roles `IsSystemRole && Name == AuditorRoleName`), llamado en el arranque después de `SyncPermissionCatalogAsync`.

- [ ] **Step 1: Tests que fallan:** `base_roles_auditor_reads_audit_and_analyst_does_not` (después de `CreateBaseRolesAsync`: Auditor tiene `audit.read`, Analista no, Administrador sí); `existing_auditor_roles_get_audit_read_once` (rol Auditor sin el permiso → tras dos llamadas a `EnsureAuditorCanReadAuditAsync` tiene exactamente una fila `audit.read`); `tenant_admin_has_audit_read` vía `Permissions.Has`.
- [ ] **Step 2:** FAIL.
- [ ] **Step 3:** Implementar; en `CreateBaseRolesAsync` el analista excluye también `Permissions.AuditRead`.
- [ ] **Step 4:** PASS (suite unitaria completa).
- [ ] **Step 5: Commit** `feat: audit.read permission for the auditor role`.

### Task 4: Consulta, vista legible y exportación

**Files:**
- Create: `src/HumanFlow.Web/Data/Auditing/AuditQuery.cs`, `src/HumanFlow.Web/Data/Auditing/AuditLabels.cs`
- Test: `tests/HumanFlow.Tests/Auditing/AuditQueryTests.cs`

**Interfaces:**
- Consumes: `AuditEntry`, `AuditChange`, `SetActor` (Tasks 1-2).
- Produces:
  - `public sealed record AuditFilter(DateOnly From, DateOnly To, string? UserId, Guid? EmployeeId, string? EntityType, AuditAction? Action)`.
  - `public sealed record AuditRow(DateTimeOffset OccurredAt, string UserName, string Action, string EntityType, string? Record, IReadOnlyList<string> Changes)` — todo ya en español.
  - `static Task<(IReadOnlyList<AuditRow> Rows, int Total)> AuditQuery.SearchAsync(ApplicationDbContext db, Guid tenantId, AuditFilter filter, int page, int pageSize)` — más reciente primero; `To` inclusivo (hasta el fin del día).
  - `static Task<byte[]> AuditQuery.ExportAsync(ApplicationDbContext db, Guid tenantId, AuditFilter filter)` — .xlsx con ClosedXML, hoja "Auditoría", columnas `Fecha y hora | Operador | Acción | Tipo de dato | Registro | Cambios`, todas las filas del filtro; agrega y guarda un `AuditEntry` `Exported` (EntityType `"AuditEntry"`, EntityId `"export"`, Changes = filtros usados).
  - `static class AuditLabels { string Entity(string type); string Field(string field); string Action(AuditAction a); }` — acciones: Alta, Modificación, Baja, Reactivación, Exportación; entidades: las de `ApplicationDbContext` en español (Legajo, Sueldo, Licencia, Puesto, Área, Sede, Feriado, Usuario, Rol, Permiso de rol, Convenio, Tenant, …); campos frecuentes; sin traducción → nombre técnico.
  - Cambios formateados `"{Campo}: {old} → {new}"` (alta: `"{Campo}: {new}"`); Guids de `EmployeeId`, `JobPositionId`, `OrganizationUnitId`, `WorkLocationId`, `HolidayLocationId` se reemplazan por nombre (legajo: número y nombre) si existen; si no, el Guid.

- [ ] **Step 1: Tests que fallan:** `search_filters_by_employee_and_period`; `search_is_newest_first_and_paged`; `changes_are_rendered_in_spanish_with_names` (cambio de `JobPositionId` muestra `"Puesto: Analista → Jefe"`; acción `"Modificación"`; entidad `"Legajo"`); `unknown_field_falls_back_to_technical_name`; `export_contains_filtered_rows_and_records_an_export_entry` (abrir el .xlsx con ClosedXML: encabezados exactos, N filas; existe entrada `Exported` con el actor).
- [ ] **Step 2:** FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** PASS.
- [ ] **Step 5: Commit** `feat: audit search, Spanish rendering and Excel export`.

### Task 5: Pantalla `/audit`, menú y enlace desde el legajo

**Files:**
- Create: `src/HumanFlow.Web/Components/Pages/Audit/AuditLog.razor`
- Modify: `src/HumanFlow.Web/Components/Layout/NavMenu.razor` (ítem "Auditoría" bajo `AuthorizeView Policy="@Policies.AuditRead"`), página del legajo (enlace "Ver auditoría de este legajo" → `/audit?employee={id}` visible solo con `audit.read`)
- Test: `tests/HumanFlow.ComponentTests/AuditLogTests.cs`

**Interfaces:**
- Consumes: `AuditQuery.SearchAsync/ExportAsync`, `AuditFilter`, `AuditRow` (Task 4), `Policies.AuditRead` (Task 3).

Página `@attribute [Authorize(Policy = Policies.AuditRead)]`, InteractiveServer, clases del sistema de diseño (`hf-*`, `btn btn-primary`, tablas unificadas); sin estilos inline nuevos. Filtros: desde/hasta (por defecto últimos 30 días), operador (select de usuarios del tenant), legajo (`?employee=` precargado), tipo de dato (select con `AuditLabels`), acción. Paginado de 50. "Exportar a Excel" descarga el archivo (mecanismo de descarga ya usado en la app; si no hay, `DotNetStreamReference` + JS `downloadFileFromStream`), nombre `auditoria-{yyyyMMdd}.xlsx`. Verificar permiso del lado del servidor antes de buscar y exportar (`CurrentUser.CanAsync(Permissions.AuditRead)`).

- [ ] **Step 1: Tests bUnit que fallan:** `auditor_sees_entries_newest_first`; `employee_query_parameter_filters_the_list`; `without_audit_read_the_page_shows_no_data` (sin permiso no se cargan filas y se muestra el mensaje de permiso de la app).
- [ ] **Step 2:** FAIL.
- [ ] **Step 3:** Implementar página, menú y enlace.
- [ ] **Step 4:** PASS; las 3 suites completas y build Release `-warnaserror:nullable` → 0 errores.
- [ ] **Step 5:** Verificación manual con la app (`/audit` como admin del demo: editar un legajo y ver la entrada; exportar).
- [ ] **Step 6: Commit** `feat: audit log screen with filters and export`. Actualizar `README.md` (sección de auditoría) en el mismo commit.
