# Ubicaciones de trabajo y feriados por ubicación — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sedes por empresa, lugar de trabajo con historial por empleado, feriados por país/provincia resueltos día por día, días hábiles en cada licencia, generador de feriados de Uruguay.

**Architecture:** Lógica pura en `HumanFlow.Domain` (resolución de jurisdicción, días no hábiles por tramos, generador UY) probada con xUnit; persistencia EF Core + RLS en `HumanFlow.Web/Data`; UI Blazor en Datos maestros y en el legajo. Un único punto de carga (`WorkplaceCalendar`) arma los datos para la UI.

**Tech Stack:** .NET 10, Blazor Server, EF Core (SQL Server, InMemory en tests), xUnit.

**Spec:** `docs/superpowers/specs/2026-12-01-work-locations-design.md`

## Global Constraints

- Tablas nuevas con `TenantId`: implementar `ITenantScoped`, heredar `AuditableEntity`, soft delete (`IsDeleted`), y agregarlas a `rls.TenantIsolation` en la migración (copiar el bloque SQL de `20261129180510_PhaseR_EmployeeImport.cs`).
- UI y mensajes en español; fechas `dd/MM/yyyy`; inputs de fecha con `HfInputDate`.
- Reglas legales solo advierten y piden motivo; nunca bloquean.
- Legajos sin lugar asignado → país del tenant (`Tenant.CountryCode`), comportamiento idéntico al actual.
- `EndDate` de `EmployeeWorkplace` **inclusivo**, como `PositionHistory` (al abrir un período nuevo, el anterior cierra en `nuevo.StartDate.AddDays(-1)`).
- Provincia/estado: texto `StateName`, comparado con `EmployeeImport.Normalize`.
- Migraciones: matar `HumanFlow.Web.exe`, `dotnet build`, `dotnet ef migrations add <Nombre> --project src/HumanFlow.Web --no-build -o Data/Migrations`, compilar de nuevo antes de arrancar.
- Feriados de UY: verificar contra Ley 16.805 / Ley 17.414 y el calendario oficial del MTSS; no confiar solo en resúmenes web.

## Review Focus

1. Empleado sin ningún `EmployeeWorkplace` (todos los legajos actuales) → debe usar exactamente los feriados AR del tenant como hoy. *(Task 2 y Task 5)*
2. Rango de fechas que empieza antes del primer período o cae en un hueco → el tramo sin período usa el país del tenant. *(Task 2)*
3. Sede desactivada usada en historial → sigue resolviendo su jurisdicción; no aparece para nuevas asignaciones. *(Task 2 y Task 7)*
4. Feriado provincial con acento/mayúsculas distintos ("Cordoba" vs "Córdoba") → aplica igual. *(Task 2)*
5. Feriado de otro país cargado en un año → no impide la carga automática AR/UY de ese año. *(Task 4)*

---

### Task 1: Modelo, migración y países

**Files:**
- Create: `src/HumanFlow.Domain/Organization/WorkLocation.cs`, `src/HumanFlow.Domain/Employees/EmployeeWorkplace.cs`
- Modify: `src/HumanFlow.Domain/Labor/Holiday.cs`, `src/HumanFlow.Domain/Tenancy/TenantCountries.cs`, `src/HumanFlow.Domain/Employees/EmployeeEventTypes.cs`, `src/HumanFlow.Web/Data/ApplicationDbContext.cs`
- Create: migración `PhaseS_WorkLocations`
- Test: `tests/HumanFlow.Tests/Tenancy/TenantCountriesTests.cs`

**Interfaces — Produces:**
- `WorkLocation { Guid TenantId; string Name; string? Code; string CountryCode; string? StateName; Guid? CityId; string? AddressStreet; bool IsActive = true }`
- `enum WorkMode { OnSite = 1, Remote = 2 }`, `enum HolidaySource { Own = 1, Location = 2 }`
- `EmployeeWorkplace { Guid TenantId; Guid EmployeeId; DateOnly StartDate; DateOnly? EndDate; WorkMode Mode; Guid? WorkLocationId; string? CountryCode; string? StateName; Guid? CityId; HolidaySource HolidaySource = Own; Guid? HolidayLocationId; string? Notes; string? OverrideReason }`
- `Holiday.CountryCode` (string, max 2, requerido) y `Holiday.StateName` (string?, max 100)
- `EmployeeEventTypes.WorkplaceChanged = "workplace-changed"`
- `DbSet<WorkLocation> WorkLocations`, `DbSet<EmployeeWorkplace> EmployeeWorkplaces`

- [ ] **Step 1:** Test: `TenantCountries.NameOf("PA") == "Panamá"`, `NameOf("KN") == "San Cristóbal y Nieves"`. Correr → FAIL.
- [ ] **Step 2:** Agregar ambos países (orden alfabético por nombre), entidades, enums, propiedades de `Holiday`, tipo de evento.
- [ ] **Step 3:** `ApplicationDbContext`: índice único `WorkLocation (TenantId, Name)` filtrado `[IsDeleted] = 0`; índice `EmployeeWorkplace (TenantId, EmployeeId, StartDate)`; reemplazar el índice único de `Holiday (TenantId, Date)` por `(TenantId, CountryCode, StateName, Date)` filtrado `[IsDeleted] = 0`; longitudes `CountryCode` 2, `StateName` 100, `Name` 150.
- [ ] **Step 4:** Generar migración. Columna `Holidays.CountryCode` con `defaultValue: "AR"` y luego SQL `UPDATE h SET CountryCode = ISNULL(t.CountryCode,'AR') FROM Holidays h JOIN Tenants t ON t.Id = h.TenantId` (con RLS: ejecutar tras `EXEC sp_set_session_context N'HF_Bypass', 1;`). Agregar `WorkLocations` y `EmployeeWorkplaces` a RLS (Up y Down).
- [ ] **Step 5:** `dotnet build` y `dotnet test` → PASS. Arrancar la app (aplica la migración); verificar con sqlcmd que todas las filas de `Holidays` tienen `CountryCode = 'AR'`.
- [ ] **Step 6:** Commit `feat: work locations model and holiday jurisdiction`.

### Task 2: Resolución de jurisdicción y días no hábiles por tramos (dominio)

**Files:**
- Create: `src/HumanFlow.Domain/Labor/WorkJurisdiction.cs`
- Test: `tests/HumanFlow.Tests/Labor/WorkJurisdictionTests.cs`

**Interfaces — Consumes:** Task 1. **Produces:**
- `sealed record WorkJurisdiction(string CountryCode, string? StateName)`
- `sealed record HolidayEntry(DateOnly Date, string CountryCode, string? StateName, bool IsDayOff)`
- `static class WorkplaceRules`:
  - `EmployeeWorkplace? At(IReadOnlyList<EmployeeWorkplace> periods, DateOnly date)`
  - `WorkJurisdiction HolidayJurisdiction(EmployeeWorkplace? wp, IReadOnlyDictionary<Guid, WorkLocation> locations, string? tenantCountry)`
  - `string LawCountry(EmployeeWorkplace? wp, IReadOnlyDictionary<Guid, WorkLocation> locations, string? tenantCountry)` (sede → país de la sede; remoto → su país; null → tenant ?? "AR")
  - `IReadOnlySet<DateOnly> NonWorkingDays(IReadOnlyList<EmployeeWorkplace> periods, IReadOnlyDictionary<Guid, WorkLocation> locations, IReadOnlyList<HolidayEntry> holidays, string? tenantCountry, DateOnly from, DateOnly toInclusive)`
  - `bool Applies(HolidayEntry h, WorkJurisdiction j)` — `IsDayOff`, mismo país, y `h.StateName` null o igual normalizado
  - `string? Overlap(IReadOnlyList<EmployeeWorkplace> periods, DateOnly newStart)` → mensaje de error si `newStart <= StartDate` del período abierto; null si ok.

- [ ] **Step 1:** Tests:
  - `on_site_uses_location_country_and_state` → sede UY/Montevideo ⇒ `("UY","Montevideo")`; `LawCountry == "UY"`.
  - `remote_own_uses_own_country` → remoto ES/Madrid Own ⇒ `("ES","Madrid")`, ley `"ES"`.
  - `remote_with_location_takes_holidays_from_location_but_law_from_own_country` → remoto ES con sede UY ⇒ feriados `("UY","Montevideo")`, ley `"ES"`.
  - `no_workplace_falls_back_to_tenant_country` ⇒ `("AR", null)`, ley `"AR"`.
  - `inactive_location_still_resolves`.
  - `provincial_holiday_matches_ignoring_accents` → feriado "Cordoba" aplica a "Córdoba"; no a "Mendoza".
  - `non_working_days_are_resolved_per_period` → AR hasta 30/06/2026, UY desde 01/07/2026; feriados 25/05 AR, 09/07 AR, 18/07 UY ⇒ set 2026 = {25/05, 18/07}.
  - `gap_before_first_period_uses_tenant_country` → primer período desde 01/03/2026; feriado AR 16/02/2026 incluido.
  - `holiday_with_is_day_off_false_is_ignored`.
  - `new_period_must_start_after_open_period`.
- [ ] **Step 2:** Correr → FAIL.
- [ ] **Step 3:** Implementar. `NonWorkingDays`: agrupar feriados por fecha; recorrer `from..toInclusive`, resolver jurisdicción con `At` y agregar la fecha si algún feriado `Applies`.
- [ ] **Step 4:** `dotnet test --filter WorkJurisdictionTests` → PASS.
- [ ] **Step 5:** Commit `feat: resolve holiday jurisdiction per workplace period`.

### Task 3: Generador de feriados de Uruguay

**Files:**
- Create: `src/HumanFlow.Domain/Labor/UruguayHolidays.cs`
- Test: `tests/HumanFlow.Tests/Labor/UruguayHolidaysTests.cs`

**Interfaces — Produces:** `static IReadOnlyList<HolidayDefinition> UruguayHolidays.Generate(int year)`; `static DateOnly UruguayHolidays.Movable(DateOnly d)`. Reusar `ArgentinaHolidays.EasterSunday`.

- [ ] **Step 1:** Fijar el calendario oficial UY 2026 y 2027 (MTSS / IMPO, Leyes 16.805 y 17.414). Anotar la fuente en un comentario del test.
- [ ] **Step 2:** Tests:
  - `paid_holidays_are_national` → 1/1, 1/5, 18/7, 25/8, 25/12 con `Kind == National`.
  - `working_holidays_are_non_working_day_kind` → 6/1 y 2/11 con `Kind == NonWorkingDay`.
  - `carnival_and_tourism_week_follow_easter_2026` → Carnaval 16/02 y 17/02/2026; Turismo 30/03–03/04/2026.
  - `movable_rule` → martes/miércoles ⇒ lunes anterior; jueves/viernes ⇒ lunes siguiente; lunes/sábado/domingo sin cambio.
  - `years_2026_and_2027_match_official_calendar` → 19/4, 18/5 y 12/10 trasladados según la fuente del Step 1.
- [ ] **Step 3:** FAIL → implementar (`National` para pagos; `NonWorkingDay` para laborables, incluidos Carnaval y Turismo) → PASS.
- [ ] **Step 4:** Commit `feat: Uruguay national holidays generator`.

### Task 4: Carga de feriados por país y siembra automática

**Files:**
- Modify: `src/HumanFlow.Web/Data/TenantSetup.cs:36-60`, `src/HumanFlow.Web/Data/StartupInitializer.cs:457-480`, llamadas a `SeedArgentineHolidaysAsync`
- Test: `tests/HumanFlow.Tests/Labor/HolidaySeedingTests.cs` (EF InMemory, patrón de `EmployeeImportTests`)

**Interfaces — Consumes:** Tasks 1, 3. **Produces:**
- `Task<int> TenantSetup.SeedNationalHolidaysAsync(ApplicationDbContext db, Guid tenantId, string countryCode, int year)` — "AR" y "UY"; omite fechas existentes de ese país sin provincia; setea `CountryCode`. Reemplaza a `SeedArgentineHolidaysAsync` en todas sus llamadas.
- `Task<IReadOnlySet<string>> TenantSetup.JurisdictionCountriesAsync(ApplicationDbContext db, Guid tenantId)` — país del tenant ∪ países de sedes activas ∪ países de remotos con período abierto.

- [ ] **Step 1:** Tests: `uy_seed_sets_country_code`, `ar_seed_not_blocked_by_uy_holidays_same_year`, `seed_is_idempotent`, `jurisdiction_countries_include_locations_and_remote`.
- [ ] **Step 2:** FAIL → implementar → PASS.
- [ ] **Step 3:** `EnsureHolidaysAsync`: para cada tenant, para cada país de `JurisdictionCountriesAsync ∩ {AR, UY}`, años actual y siguiente, sembrar si no hay feriados de ese país en ese año.
- [ ] **Step 4:** `dotnet test` → PASS. Commit `feat: seed national holidays per jurisdiction (AR, UY)`.

### Task 5: Calendario del empleado y uso en los cálculos del legajo

**Files:**
- Create: `src/HumanFlow.Web/Data/WorkplaceCalendar.cs`
- Modify: `src/HumanFlow.Web/Components/Pages/Employees/EmployeeDetail.razor` (carga ≈1605-1640; país ≈2486 y ≈2510; listado de licencias ≈367)
- Test: `tests/HumanFlow.Tests/Employees/WorkplaceCalendarTests.cs`

**Interfaces — Consumes:** Task 2. **Produces:**
- `sealed class EmployeeCalendar { IReadOnlyList<EmployeeWorkplace> Periods; IReadOnlyDictionary<Guid, WorkLocation> Locations; string? TenantCountry; IReadOnlySet<DateOnly> NonWorkingDays(DateOnly from, DateOnly toInclusive); string LawCountryAt(DateOnly date); EmployeeWorkplace? Current(DateOnly today) }`
- `static Task<EmployeeCalendar> WorkplaceCalendar.LoadAsync(ApplicationDbContext db, Guid tenantId, Guid employeeId)` — períodos, sedes (incluidas inactivas) y feriados `IsDayOff` del tenant como `HolidayEntry`.

- [ ] **Step 1:** Tests (InMemory): `employee_without_workplace_gets_tenant_holidays`, `uy_holiday_does_not_affect_ar_employee`, `law_country_follows_period_at_date`.
- [ ] **Step 2:** FAIL → implementar → PASS.
- [ ] **Step 3:** `EmployeeDetail.razor`: `_nonWorkingDays` = `_calendar.NonWorkingDays(1/1 del año anterior, 31/12 del año siguiente)`; `LeaveCompliance.Warnings` usa `_calendar.LawCountryAt(inicio de la licencia)`; `TerminationCompliance.Assess` usa `LawCountryAt(fecha de egreso)`; `_appliesLct` usa `LawCountryAt(hoy)`.
- [ ] **Step 4:** En cada licencia con fin conocido: `"{corridos} días corridos · {hábiles} días hábiles"` con `ArgentinaLct.CountWorkingDays(start, fin + 1, set)`, para todos los países.
- [ ] **Step 5:** `dotnet test` → PASS. Commit `feat: holidays and labor law follow the employee workplace`.

### Task 6: Datos maestros — Ubicaciones y Feriados por país

**Files:**
- Modify: `src/HumanFlow.Web/Components/Pages/MasterData/MasterData.razor` (pestaña nueva; Feriados ≈494 y ≈987-1066)

**Interfaces — Consumes:** Tasks 1, 4.

- [ ] **Step 1:** Pestaña **Ubicaciones** (antes de Feriados): tabla Nombre / País / Prov.–Estado / Ciudad / Empleados (períodos abiertos) / Estado; alta y edición (Nombre requerido y único; País de `TenantCountries.All`; Provincia texto; Ciudad opcional de `City` del país; Dirección); Desactivar/Activar; Borrar solo si ningún `EmployeeWorkplace` la referencia ("Está usada en el historial de N legajo(s): desactívela").
- [ ] **Step 2:** Pestaña **Feriados**: selector País (default país del tenant) y Provincia opcional; lista filtrada por país con columna Provincia; "Cargar feriados nacionales {año}" visible para AR y UY (`SeedNationalHolidaysAsync`); duplicado = mismo país + provincia + fecha.
- [ ] **Step 3:** Botón **"Copiar año anterior"**: copia los feriados del país seleccionado del año −1 al año elegido (fecha/nombre/tipo/provincia), omite existentes; mensaje "Se copiaron N feriados. Revise los que cambian de fecha cada año."
- [ ] **Step 3b:** `Admin/Tenants.razor`: bajo el selector de país, ayuda "País por defecto: se usa para legajos sin lugar de trabajo asignado."
- [ ] **Step 4:** Navegador: crear "Montevideo – Casa central" (UY/Montevideo), "Buenos Aires" (AR/CABA), "Charlestown" (KN/Nevis); cargar UY 2026; agregar un feriado KN/Nevis; log sin `fail:`. Commit `feat: work locations and per-country holidays in master data`.

### Task 7: Legajo — Lugar de trabajo, alta y lista

**Files:**
- Create: `src/HumanFlow.Web/Data/WorkplaceService.cs`
- Modify: `src/HumanFlow.Domain/Labor/WorkJurisdiction.cs`, `EmployeeDetail.razor` (sección junto a Puesto), `src/HumanFlow.Web/Components/Pages/Employees/Employees.razor` (alta y lista)
- Test: `tests/HumanFlow.Tests/Employees/WorkplaceServiceTests.cs`

**Interfaces — Consumes:** Tasks 1, 2, 5. **Produces:**
- `sealed record WorkplaceInput(DateOnly StartDate, WorkMode Mode, Guid? WorkLocationId, string? CountryCode, string? StateName, Guid? CityId, HolidaySource HolidaySource, Guid? HolidayLocationId, string? Notes)`
- `static IReadOnlyList<string> WorkplaceRules.ChangeWarnings(string? currentLawCountry, bool isFirstAssignment)` → solo si país actual "AR" y no es primera asignación: "Cambio del lugar de trabajo (art. 66 LCT): no puede alterar condiciones esenciales del contrato ni causar perjuicio material o moral al trabajador."
- `static Task<string?> WorkplaceService.ChangeAsync(ApplicationDbContext db, Guid tenantId, Guid employeeId, WorkplaceInput input, string? overrideReason)` → null si ok o mensaje de error. Valida sede activa (OnSite), país (Remote), sede de feriados (`HolidaySource.Location`), `Overlap`; cierra período abierto (`EndDate = StartDate - 1`), crea nuevo, evento `WorkplaceChanged` "Lugar de trabajo: {antes} → {después}" (+ " Motivo: …").
- `static Task<string?> WorkplaceService.UpdateLastAsync(ApplicationDbContext db, Guid tenantId, Guid periodId, WorkplaceInput input)` y `DeleteLastAsync(ApplicationDbContext db, Guid tenantId, Guid periodId)` — solo el último; borrar reabre el anterior; evento de corrección; sin art. 66.
- `static string WorkplaceService.Describe(EmployeeWorkplace wp, IReadOnlyDictionary<Guid, WorkLocation> locations)` → "Montevideo – Casa central" | "Remoto · España (Madrid) · feriados de Montevideo – Casa central".

- [ ] **Step 1:** Tests: `change_closes_open_period_and_opens_new`, `first_assignment_has_no_art66_warning`, `ar_change_warns_art66`, `uy_change_has_no_warning`, `cannot_start_before_open_period`, `only_last_period_can_be_deleted_and_previous_reopens`, `inactive_location_rejected_for_new_assignment`, `event_is_recorded`.
- [ ] **Step 2:** FAIL → implementar → PASS.
- [ ] **Step 3:** `EmployeeDetail.razor` sección "Lugar de trabajo": actual (`Describe`), "Ley laboral aplicada: {país}" (+ " (sin reglas cargadas)" si no es AR), historial, "Cambiar lugar" (permiso `EmployeesManage`), editar/borrar en la última fila; fecha desde por defecto = hoy, o `HireDate` en la primera asignación; advertencias + motivo con el patrón de licencias (`_leaveWarnings` / `_leaveOverrideReason`). Tras guardar, recargar `_calendar`.
- [ ] **Step 4:** `Employees.razor`: en el alta, "Lugar de trabajo" opcional (sede o remoto + país), preseleccionada si hay exactamente una sede activa; crea período desde `HireDate` (o hoy). En la lista, columna "Ubicación" (`Describe` del período abierto) y filtro por sede / "Remoto".
- [ ] **Step 5:** `dotnet test` → PASS. Commit `feat: employee workplace with history in employee record`.

### Task 8: Verificación de punta a punta

- [ ] **Step 1:** Navegador (Demo Company): EMP-0001 → Buenos Aires; EMP-0003 → Montevideo; EMP-0006 → remoto ES con feriados de Montevideo; EMP-0007 → Charlestown.
- [ ] **Step 2:** Feriado KN/Nevis en día hábil; licencias que lo cruzan para EMP-0007 y EMP-0001 → solo EMP-0007 muestra un día hábil menos.
- [ ] **Step 3:** Licencia de EMP-0003 sobre 18/07/2026 → descuenta el feriado UY, sin advertencias LCT; EMP-0001 mantiene advertencias LCT; EMP-0006 sin advertencias.
- [ ] **Step 4:** Cambiar EMP-0001 a Montevideo → advertencia art. 66 + motivo; evento en la línea de tiempo.
- [ ] **Step 5:** "Tenant Prueba" (sin sedes) → feriados y advertencias como antes. Log sin `fail:`. `dotnet test` → PASS.
- [ ] **Step 6:** Actualizar memoria del proyecto; preguntar al usuario antes del push.
