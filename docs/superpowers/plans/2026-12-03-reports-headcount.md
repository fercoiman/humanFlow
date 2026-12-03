# Informes — etapa 1 Dotación (Phase U) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sección `/reports` con Activos, Bajas, Por sede y área, Rotación y Antigüedad: tablas filtrables, números clave, gráficos SVG propios y exportación a Excel, correctos para cualquier fecha pasada aun con reingresos.

**Architecture:** Un cálculo puro de dominio reconstruye los períodos de empleo de cada legajo (alta + reingresos vs. bajas). Un servicio web carga una "foto" del tenant (legajos, bajas, reingresos, historial de puesto y de sede) y arma cada informe como filas en español. La página usa esas filas para la tabla, el gráfico SVG y el .xlsx.

**Tech Stack:** .NET 10, Blazor Server, EF Core 10, ClosedXML 0.105, xUnit, bUnit 2.

**Spec:** `docs/superpowers/specs/2026-12-03-reports-design.md`

## Global Constraints

- UI en español. Baja lógica siempre. Sin JS nuevo para gráficos (SVG en Razor); la descarga usa `hfDownloadFile` existente.
- Build Release `-warnaserror:nullable`; 3 suites verdes. `taskkill //F //IM HumanFlow.Web.exe` antes de compilar.
- Toda consulta filtra por `tenantId` explícito; legajos con `IsDeleted` o en `Draft` no cuentan.
- Nada de push/merge sin confirmación del usuario.

## Rulings sobre la spec (al planificar)

- **R1 — Bajas múltiples.** `TerminationRecord` tiene índice **único** por `EmployeeId`: una segunda baja tras un reingreso falla al guardar (bug previo, rompe la rotación). Se cambia a índice no único `(TenantId, EmployeeId)` y el legajo muestra la baja más reciente.
- **R2 — Origen de los tramos.** Inicio del primer tramo = `Employee.HireDate`; reingresos = `EmployeeEvent` tipo `rehired` (`OccurredAt` es mediodía UTC de la fecha → `DateOnly.FromDateTime(OccurredAt.UtcDateTime)`); fines = `TerminationRecord.ExitDate` no borrados. Se ignora `Employee.TerminationDate` (redundante).
- **R3 — Rotación mensual** = bajas del mes / promedio(dotación al primer día, dotación al último día) × 100; **anual móvil** = bajas de los 12 meses / promedio de las 13 fotos de fin de mes × 100. Redondeo a 1 decimal.
- **R4 — Fecha de egreso:** el empleado cuenta como activo **el día de egreso** y deja de contar al día siguiente.

## Review Focus

1. Empleado con alta, baja y reingreso: activo antes de la baja, inactivo entre baja y reingreso, activo después. Test en Task 2.
2. Dotación por área a una fecha pasada usa el área de ese momento (`PositionHistory`), no la actual. Test en Task 4.
3. Legajo sin `HireDate` (dato viejo) o en borrador: no cuenta ni rompe el cálculo. Test en Task 2.
4. Mes sin dotación (tenant nuevo): rotación 0, no división por cero. Test en Task 2.
5. Usuario sin "Ver informes": no ve datos ni menú. Test en Task 6.

---

### Task 1: Varias bajas por legajo (R1)

**Files:** Modify `src/HumanFlow.Web/Data/ApplicationDbContext.cs` (índice `TerminationRecord`), página/legajo donde se elige la baja vigente (`EmployeeDetail.razor` ~293-298: ordenar por `ExitDate` desc); migración `PhaseU_MultipleTerminations`. Test: `tests/HumanFlow.IntegrationTests/UniqueIndexTests.cs`.

- [ ] **Step 1: Test de integración que falla** `an_employee_can_be_terminated_again_after_rehire`: dos `TerminationRecord` del mismo legajo (ExitDate 2025-03-31 y 2026-06-30) se guardan sin `DbUpdateException`.
- [ ] **Step 2:** FAIL (índice único).
- [ ] **Step 3:** `HasIndex(x => new { x.TenantId, x.EmployeeId })` no único; `dotnet ef migrations add PhaseU_MultipleTerminations`; el legajo toma la baja de `ExitDate` más reciente.
- [ ] **Step 4:** 3 suites PASS.
- [ ] **Step 5: Commit** `fix: allow a new termination after a rehire`.

### Task 2: Períodos de empleo y cálculos (dominio puro)

**Files:** Create `src/HumanFlow.Domain/Reports/EmploymentPeriods.cs`, `src/HumanFlow.Domain/Reports/HeadcountMath.cs`. Test: `tests/HumanFlow.Tests/Reports/EmploymentPeriodsTests.cs`, `HeadcountMathTests.cs`.

**Interfaces (Produces):**
- `public sealed record EmploymentPeriod(DateOnly Start, DateOnly? End)`.
- `static IReadOnlyList<EmploymentPeriod> EmploymentPeriods.Build(DateOnly? hireDate, IEnumerable<DateOnly> rehireDates, IEnumerable<DateOnly> exitDates)` — inicios ordenados (hire + rehires) emparejados con la primera baja ≥ inicio; último sin baja = abierto; sin `hireDate` y sin reingresos → vacío.
- `static bool EmploymentPeriods.IsActiveOn(IReadOnlyList<EmploymentPeriod> periods, DateOnly date)` (R4).
- `enum ExitCategory { Voluntary, Involuntary, Other }`; `static ExitCategory HeadcountMath.Categorize(ExitType t)` — Voluntary/Abandonment → Voluntary; Involuntary/DismissalForCause → Involuntary; resto → Other.
- `static string HeadcountMath.SeniorityBand(DateOnly since, DateOnly at)` → `"Menos de 1 año"`, `"1 a 3 años"`, `"3 a 5 años"`, `"5 a 10 años"`, `"Más de 10 años"` (límite inferior inclusivo en años cumplidos); `static IReadOnlyList<string> HeadcountMath.SeniorityBands` en ese orden.
- `static decimal HeadcountMath.TurnoverRate(int exits, double averageHeadcount)` → 0 si promedio ≤ 0; si no `Math.Round(exits / avg * 100, 1)`.

- [ ] **Step 1: Tests que fallan:** `single_hire_is_open`; `exit_closes_the_period_and_is_inclusive` (activo el 2026-03-31, no el 2026-04-01); `rehire_opens_a_new_period` (alta 2020-01-10, baja 2024-05-31, reingreso 2025-02-01 → activo 2023-01-01, inactivo 2024-12-01, activo 2026-01-01) (Review Focus 1); `rehire_and_new_exit` (tres fechas → dos tramos cerrados); `no_hire_date_means_no_periods` (Review Focus 3); `exit_categories`; `seniority_bands_on_boundaries` (since 2021-06-01: at 2022-05-31 → "Menos de 1 año", at 2022-06-01 → "1 a 3 años", at 2031-06-01 → "Más de 10 años"); `turnover_with_zero_headcount_is_zero` (Review Focus 4); `turnover_rounds_to_one_decimal` (3 bajas / 37.5 → 8.0).
- [ ] **Step 2:** FAIL. **Step 3:** implementar. **Step 4:** PASS.
- [ ] **Step 5: Commit** `feat: employment periods and headcount math`.

### Task 3: Permiso "Ver informes"

**Files:** `Permissions.cs` (`ReportsRead = "reports.read"`, `new(ReportsRead, "Informes", "Ver informes", false)`), `AdminAuthorization.cs` (`Policies.ReportsRead`), `TenantSetup.cs` (`EnsureSystemRolesCanReadReportsAsync`: roles de sistema Analista RRHH y Auditor sin `reports.read` lo reciben; idempotente), `StartupInitializer.cs` (llamarlo tras `EnsureAuditorCanReadAuditAsync`). Test: `tests/HumanFlow.Tests/Tenancy/BaseRolesTests.cs`.

- [ ] **Step 1: Tests que fallan:** `base_roles_analyst_and_auditor_read_reports` (los 3 roles base tienen `reports.read`); `existing_system_roles_get_reports_read_once` (Analista y Auditor sin el permiso → 1 fila cada uno tras dos llamadas; rol propio "Consulta" no recibe nada).
- [ ] **Step 2:** FAIL. **Step 3:** implementar. **Step 4:** PASS.
- [ ] **Step 5: Commit** `feat: reports.read permission`.

### Task 4: Servicio de informes de dotación

**Files:** Create `src/HumanFlow.Web/Data/Reports/HeadcountReport.cs`. Test: `tests/HumanFlow.Tests/Reports/HeadcountReportTests.cs` (InMemory).

**Interfaces (Produces):**
- `public sealed record HeadcountFilter(Guid? WorkLocationId, Guid? OrganizationUnitId, Guid? JobPositionId)`; `HeadcountFilter.None`.
- `public sealed record ActiveRow(Guid EmployeeId, string EmployeeNumber, string Name, string Position, string Unit, string Workplace, DateOnly HireDate, string Seniority, bool OnLeave)`.
- `public sealed record ExitRow(Guid EmployeeId, string EmployeeNumber, string Name, string Position, string Unit, string Workplace, DateOnly ExitDate, string ExitType, string SeniorityAtExit)`.
- `public sealed record GroupRow(string Label, int Count, decimal Percent)`.
- `public sealed record MonthRow(DateOnly Month, int HeadcountAtEnd, int Exits, decimal TurnoverRate, int VoluntaryExits, int InvoluntaryExits)`.
- `sealed class HeadcountReport` creado con `static Task<HeadcountReport> LoadAsync(ApplicationDbContext db, Guid tenantId)` (una sola carga por pantalla; todo lo demás en memoria):
  - `IReadOnlyList<ActiveRow> Active(DateOnly at, HeadcountFilter filter)` — orden por legajo; "Sin asignar" si no hay dato a esa fecha; `Seniority` = banda de `HeadcountMath`; `OnLeave` = licencia que cubre `at`.
  - `IReadOnlyList<ExitRow> Exits(DateOnly from, DateOnly to)` — puesto/área/sede al día de egreso; `ExitType` con `EmployeeLabels.ExitTypeName`.
  - `IReadOnlyList<GroupRow> ByUnit(DateOnly at)`, `ByWorkplace(DateOnly at)` — orden por cantidad desc; porcentaje 1 decimal; remotos agrupados como "Remoto".
  - `IReadOnlyList<MonthRow> Monthly(DateOnly lastMonth, int months = 12)` (R3).
  - `decimal AnnualTurnover(DateOnly lastMonth)` (R3).
  - `IReadOnlyList<GroupRow> BySeniority(DateOnly at)` — las 5 bandas en orden, incluidas las de 0.
- Datos a la fecha: puesto/área del `PositionHistory` cuyo tramo contiene la fecha (si no hay, el valor actual del legajo — riesgo de la spec); sede/modalidad del `EmployeeWorkplace` vigente en la fecha (`WorkplaceService.Describe` para el texto).

- [ ] **Step 1: Tests que fallan:** `active_at_past_date_differs_from_today` (baja en 2026-06-30 → activo al 2026-01-01, no hoy); `area_at_a_past_date_comes_from_position_history` (cambió de Ventas a Finanzas el 2026-05-01 → ByUnit(2026-03-01) cuenta Ventas) (Review Focus 2); `filters_by_workplace_unit_and_position`; `exits_in_period_with_type_label`; `monthly_counts_and_rate` (valores conocidos: 10 activos todo el año, 1 baja en marzo → marzo 10 % aprox. según R3, total anual); `seniority_uses_recognized_date` (SeniorityDate 2015 → "Más de 10 años" aunque HireDate 2025); `drafts_and_deleted_do_not_count`; `on_leave_counts_as_active_and_is_flagged`.
- [ ] **Step 2:** FAIL. **Step 3:** implementar. **Step 4:** PASS.
- [ ] **Step 5: Commit** `feat: headcount report service`.

### Task 5: Exportación y gráficos SVG

**Files:** Create `src/HumanFlow.Web/Data/Reports/ReportExport.cs`; `src/HumanFlow.Web/Components/Shared/Charts/BarChart.razor`, `LineChart.razor`, `PieChart.razor`, `ChartPoint.cs`; estilos `.hf-chart*` en `app.css` (paleta del sitio). Tests: `tests/HumanFlow.Tests/Reports/ReportExportTests.cs`, `tests/HumanFlow.ComponentTests/ChartTests.cs`.

**Interfaces (Produces):**
- `static byte[] ReportExport.ToXlsx(string sheet, string title, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)` — fila 1 título, fila 3 encabezados en negrita, datos desde fila 4; fechas como fecha Excel `dd/MM/yyyy`; ancho ajustado.
- `public sealed record ChartPoint(string Label, decimal Value)`.
- `BarChart` (`Points`, `Title`, `ValueFormat`="0"), `LineChart` (`Points`, `Title`, `ValueFormat`), `PieChart` (`Points`, `Title`): `<svg role="img" aria-label=Title>` con `viewBox`, un `<rect>`/`<circle>`/`<path>` por punto con `<title>Label: valor</title>`, etiquetas en texto; sin puntos → mensaje "Sin datos para graficar.".

- [ ] **Step 1: Tests que fallan:** `xlsx_has_title_headers_and_rows`; `bar_chart_draws_one_bar_per_point_with_titles` (3 puntos → 3 `rect.hf-chart-bar`, `<title>` "Ventas: 5"); `line_chart_has_one_point_per_month`; `pie_chart_slices_add_up` (2 puntos 50/50 → 2 `path`); `empty_chart_shows_message`.
- [ ] **Step 2:** FAIL. **Step 3:** implementar. **Step 4:** PASS.
- [ ] **Step 5: Commit** `feat: report export and SVG charts`.

### Task 6: Pantalla `/reports`

**Files:** Create `src/HumanFlow.Web/Components/Pages/Reports/Reports.razor` (+ una pestaña por componente en `Reports/Tabs/` si supera ~250 líneas); Modify `NavMenu.razor` (ítem "Informes" con `Policies.ReportsRead`), `README.md`. Test: `tests/HumanFlow.ComponentTests/ReportsTests.cs`.

Pestañas (`nav-tabs` del sistema de diseño): **Activos** (fecha de corte por defecto hoy; filtros sede/área/puesto; números: activos, en licencia, altas del mes, bajas del mes; tabla) · **Bajas** (desde/hasta, por defecto mes anterior completo; números: total, voluntarias, involuntarias; tabla) · **Por sede y área** (fecha de corte; `BarChart` áreas, `PieChart` sedes, `LineChart` dotación últimos 12 meses; tablas) · **Rotación** (número: rotación anual; `LineChart` tasa mensual; tabla mensual) · **Antigüedad** (fecha de corte; `BarChart` + tabla). Cada pestaña: "Exportar a Excel" (`ReportExport` + `hfDownloadFile`, nombre `informe-{pestaña}-{yyyyMMdd}.xlsx`). Verificar `reports.read` en servidor al cargar y al exportar; mientras carga/exporta, filtros deshabilitados (lección de la auditoría). `HeadcountReport.LoadAsync` una vez por carga de página.

- [ ] **Step 1: Tests bUnit que fallan:** `active_tab_lists_active_employees_today`; `changing_cutoff_date_recomputes`; `by_area_tab_draws_bars`; `without_reports_read_nothing_is_shown` (Review Focus 5).
- [ ] **Step 2:** FAIL. **Step 3:** implementar. **Step 4:** 3 suites PASS + Release build.
- [ ] **Step 5:** Verificación manual en la app (cada pestaña con el demo; exportar una).
- [ ] **Step 6: Commit** `feat: headcount reports screen` (+ README).
