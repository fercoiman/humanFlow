# Informes etapa 2 — Licencias y vacaciones (Phase U2) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Pestañas Ausentes, Saldo de vacaciones y Ausentismo en `/reports`, con números clave, gráficos SVG y Excel.

**Architecture:** `LeaveReport` carga una foto del tenant (legajos no borradores, períodos de empleo, licencias, lugares de trabajo, sedes, feriados no hábiles, convenio) y calcula en memoria; un `EmployeeCalendar` por legajo da los días hábiles y la ley vigente. La página `/reports` carga `LeaveReport` junto con `HeadcountReport` y pasa ambos a las pestañas.

**Spec:** `docs/superpowers/specs/2026-12-03-reports-leaves-design.md` (base: `2026-12-03-reports-design.md`).

## Global Constraints

- UI en español; cálculos con `tenantId` explícito; Release `-warnaserror:nullable`; 3 suites verdes; sin push/merge sin confirmación.
- Saldo de vacaciones en días **corridos** (`ArgentinaLct.VacationEntitlement` + `TenantLaborSettings.ToTerms().ExtraVacationDays`, `ArgentinaLct.VacationDaysTaken`); ausentismo en días **hábiles** (`ArgentinaLct.CountWorkingDays` con `EmployeeCalendar.NonWorkingDays`).
- Regla solo si `EmployeeCalendar.LawCountryAt(31/12 del período) == "AR"`; si no, "Sin regla cargada".

## Rulings

- **R1** Fin efectivo de una licencia: `ReturnDate` (exclusivo) ?? `ExpectedReturnDate` (exclusivo) ?? día siguiente a la fecha de corte.
- **R2** Ausentismo excluye `LeaveType.Vacation`. Tasa = días hábiles de licencia en el mes / Σ días hábiles del mes de cada activo en ese mes (contando solo los días que estuvo empleado) × 100, 1 decimal, 0 si el denominador es 0.
- **R3** Saldo: incluye a quien estuvo empleado algún día del año calendario del período; `employmentStart` = inicio del período de empleo vigente al 31/12 (o el último que empezó en el año).

## Review Focus

1. Licencia que cruza el mes: solo cuentan los días hábiles dentro del mes. Test Task 1.
2. Feriado del lugar de trabajo dentro de una licencia: no cuenta como día perdido. Test Task 1.
3. Empleado con lugar de trabajo en Uruguay: "Sin regla cargada", sin romper totales. Test Task 1.
4. Licencia abierta sin regreso: cuenta hasta la fecha de corte (R1). Test Task 1.
5. Tenant sin licencias: pestañas vacías con mensaje, sin errores. Test Task 2.

---

### Task 1: Servicio `LeaveReport`

**Files:** Create `src/HumanFlow.Web/Data/Reports/LeaveReport.cs`; test `tests/HumanFlow.Tests/Reports/LeaveReportTests.cs`.

**Produces:**
- `public sealed record AbsenceRow(Guid EmployeeId, string EmployeeNumber, string Name, string Unit, string Workplace, LeaveType Type, string TypeLabel, DateOnly Start, DateOnly? Return, int WorkingDaysInPeriod)`.
- `public sealed record VacationBalanceRow(Guid EmployeeId, string EmployeeNumber, string Name, string Unit, string Workplace, string Seniority, int? Entitled, int Taken, int? Pending)` (null = sin regla).
- `public sealed record AbsenteeismMonth(DateOnly Month, int LostDays, int SicknessDays, int PossibleDays, decimal Rate)`.
- `public sealed record LostDaysRow(string Label, int Days)`.
- `sealed class LeaveReport` con `static Task<LeaveReport> LoadAsync(ApplicationDbContext db, Guid tenantId)` y:
  - `IReadOnlyList<AbsenceRow> Absences(DateOnly from, DateOnly to, LeaveType? type)` — licencias que se superponen con el período; días hábiles dentro del período; orden por inicio.
  - `IReadOnlyList<VacationBalanceRow> VacationBalances(int year)`.
  - `IReadOnlyList<AbsenteeismMonth> Absenteeism(DateOnly lastMonth, int months = 12)`.
  - `IReadOnlyList<LostDaysRow> LostDaysByType(DateOnly from, DateOnly to)`, `LostDaysByUnit(...)`, `LostDaysByWorkplace(...)` — sin vacaciones, orden desc.
- Etiquetas de tipo con `EmployeeLabels.LeaveTypeName` si existe; si no, agregar uno en `LeaveReport`.

- [ ] **Step 1: Tests que fallan:** `absences_overlap_the_period_and_count_working_days` (licencia 2026-03-30 → regreso 2026-04-06; período marzo → 2 días hábiles: lun 30 y mar 31); `return_day_is_not_absent`; `open_leave_counts_until_cutoff` (R1); `holiday_inside_leave_is_not_lost` (feriado AR nacional no hábil dentro de la licencia); `vacation_balance_ar_uses_seniority_and_convention` (antigüedad 6 años → 21 + extra 3 = 24; tomó 10 corridos → pendientes 14); `vacation_balance_outside_ar_has_no_rule` (sede UY → Entitled null, Pending null, Taken calculado); `absenteeism_excludes_vacation_and_computes_rate` (2 empleados todo el mes, 4 días hábiles de enfermedad + 5 de vacaciones → LostDays 4, Sickness 4, rate = 4 / (2×hábiles) ×100); `month_without_staff_has_zero_rate`.
- [ ] **Step 2:** FAIL. **Step 3:** implementar. **Step 4:** PASS (suite unitaria).
- [ ] **Step 5: Commit** `feat: leave and vacation report service`.

### Task 2: Pestañas en `/reports`

**Files:** Create `Components/Pages/Reports/Tabs/AbsencesTab.razor`, `VacationBalanceTab.razor`, `AbsenteeismTab.razor`; Modify `Reports.razor` (cargar `LeaveReport`; pestañas "Ausentes", "Vacaciones", "Ausentismo"), `ReportTabBase.cs` (`[Parameter] LeaveReport? Leaves`), `README.md`. Test: `tests/HumanFlow.ComponentTests/ReportsTests.cs`.

- **Ausentes:** desde/hasta (por defecto hoy–hoy), filtro tipo; números: ausentes, vacaciones, enfermedad, otras; tabla; Excel.
- **Vacaciones:** período (select de años: actual y 3 anteriores, por defecto `DefaultVacationYear(hoy)`); números: días pendientes, empleados con pendientes, sin regla; `BarChart` pendientes por área; tabla ("Sin regla cargada" en corresponde/pendientes); Excel.
- **Ausentismo:** "hasta el cierre de" (por defecto último mes cerrado); número: tasa de los 12 meses; `LineChart` tasa mensual; `BarChart` días por tipo; tablas mensual, por área y por sede; Excel.

- [ ] **Step 1: Tests bUnit que fallan:** `absences_tab_lists_who_is_out_today`; `vacation_tab_shows_balance`; `absenteeism_tab_renders_without_leaves` (Review Focus 5).
- [ ] **Step 2:** FAIL. **Step 3:** implementar. **Step 4:** 3 suites PASS + Release.
- [ ] **Step 5:** Verificación manual en la app.
- [ ] **Step 6: Commit** `feat: leave and vacation reports screen` (+ README).
