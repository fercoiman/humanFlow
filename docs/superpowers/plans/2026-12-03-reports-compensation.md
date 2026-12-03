# Informes etapa 3 — Sueldos y compensaciones (Phase U3) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Moneda UYU en los sueldos y cuatro pestañas de informes de sueldos (Nómina, Masa salarial, Aumentos, Por puesto) con moneda local + USD.

**Spec:** `docs/superpowers/specs/2026-12-03-reports-compensation-design.md`.

## Global Constraints

- UI en español; Release `-warnaserror:nullable`; 3 suites verdes; sin push/merge sin confirmación.
- Migraciones que tocan datos existentes deben apagar/prender `rls.TenantIsolation` (ver `PhaseS_WorkLocations`).
- Las pestañas de sueldos exigen `reports.read` **y** `compensation.read` (servidor).

## Rulings

- **R1** `enum Currency { ARS = 1, USD = 2, UYU = 3 }` (Domain/Employees). `SalaryHistory`: `Currency Currency` reemplaza `IsUSD`; `GrossAmountARS` se renombra `GrossAmountLocal`; nuevo `Currency LocalCurrency` (default ARS). Etiquetas: ARS "$", UYU "$U", USD "USD".
- **R2** Moneda local por país de la ley: `Currencies.LocalFor(string? country)` → UY ⇒ UYU, resto ⇒ ARS. El legajo la toma de `EmployeeCalendar.LawCountryAt(fecha de vigencia)`.
- **R3** `SalaryAmounts.Compute(Currency currency, decimal amount, Currency local, decimal ratePerUsd)` → `(decimal Local, decimal Usd)` redondeados a 2; error si `currency` no es `local` ni USD o si el tipo de cambio ≤ 0.
- **R4** Informes: subtotales por `LocalCurrency`, total general en USD; aumento % = nuevo / anterior − 1 sobre local (si la moneda local no cambió) y sobre USD.

## Review Focus

1. Sueldos existentes en USD y ARS siguen iguales después de la migración (con RLS activa). Test Task 1 (integración).
2. Empleado de Uruguay: el formulario ofrece UYU/USD y guarda local en UYU. Test Task 1.
3. Liquidación por despido de un empleado argentino sigue usando el monto en ARS. Test Task 1.
4. Totales: nunca se suman ARS con UYU. Test Task 2.
5. Sin "Ver compensaciones": las pestañas de sueldos no aparecen ni cargan datos. Test Task 3.

---

### Task 1: Moneda ARS/USD/UYU

**Files:** Create `src/HumanFlow.Domain/Employees/Currency.cs` (enum + `Currencies` con `LocalFor`, `Symbol`), `src/HumanFlow.Domain/Employees/SalaryAmounts.cs`; Modify `SalaryHistory.cs`, `ApplicationDbContext.cs` (si configura los montos), `EmployeeSalaryTab.razor` (recibe `Calendar`; radios moneda local/USD; etiqueta "Valor TC ({local} por USD)"; símbolos), `EmployeeDetail.razor` (pasa `Calendar`; `GrossAmountLocal`), `EmployeeTerminationTab.razor` (solo sueldos con `LocalCurrency == ARS`), `AuditLabels.cs`; migración `PhaseU3_SalaryCurrency` (agregar columnas, backfill `Currency = 2 WHERE IsUSD = 1`, renombrar, quitar `IsUSD`, RLS OFF/ON). Tests: `tests/HumanFlow.Tests/Employees/SalaryAmountsTests.cs`, `tests/HumanFlow.IntegrationTests/MigrationBackfillTests.cs`.

- [ ] **Step 1: Tests que fallan:** `ars_salary_keeps_amount_and_converts_to_usd` (ARS 1.000.000 a 1.000 → local 1.000.000, USD 1.000); `usd_salary_converts_to_local` (USD 2.000, UYU a 40 → local 80.000); `uyu_salary_for_uruguay` (UYU 80.000 a 40 → USD 2.000); `foreign_local_currency_is_rejected` (ARS para local UYU → error); `local_currency_by_law_country` (UY→UYU, AR→ARS, PA→ARS); integración `existing_salaries_keep_their_currency_after_migration` (migrar hasta `PhaseU_MultipleTerminations`, insertar un sueldo `IsUSD=1` y otro `IsUSD=0`, migrar sin bypass → USD y ARS, montos locales iguales a los ARS anteriores).
- [ ] **Step 2:** FAIL. **Step 3:** implementar. **Step 4:** 3 suites PASS.
- [ ] **Step 5: Commit** `feat: Uruguayan pesos in salaries`.

### Task 2: Servicio `CompensationReport`

**Files:** Create `src/HumanFlow.Web/Data/Reports/CompensationReport.cs`; test `tests/HumanFlow.Tests/Reports/CompensationReportTests.cs`.

**Produces:**
- `public sealed record PayrollRow(Guid EmployeeId, string EmployeeNumber, string Name, string Position, string Unit, string Workplace, DateOnly? EffectiveDate, Currency? LocalCurrency, decimal? Local, decimal? Usd)` (null = sin sueldo cargado).
- `public sealed record CurrencyTotal(Currency Currency, int Employees, decimal Local, decimal Usd)`.
- `public sealed record PayrollMonth(DateOnly Month, int Employees, decimal Usd, IReadOnlyList<CurrencyTotal> ByCurrency)`.
- `public sealed record RaiseRow(Guid EmployeeId, string EmployeeNumber, string Name, DateOnly EffectiveDate, string Reason, Currency LocalCurrency, decimal PreviousLocal, decimal NewLocal, decimal? LocalPercent, decimal PreviousUsd, decimal NewUsd, decimal UsdPercent)`.
- `public sealed record PositionPayRow(string Position, Currency LocalCurrency, int Employees, decimal MinLocal, decimal AvgLocal, decimal MaxLocal, decimal MinUsd, decimal AvgUsd, decimal MaxUsd)`.
- `sealed class CompensationReport`: `LoadAsync(db, tenantId)`; `Payroll(DateOnly at)`; `Totals(DateOnly at)` → `IReadOnlyList<CurrencyTotal>`; `Monthly(DateOnly lastMonth, int months = 12)`; `Raises(DateOnly from, DateOnly to)`; `ByPosition(DateOnly at)` (agrupa por puesto **y** moneda local).

- [ ] **Step 1: Tests que fallan:** `salary_in_force_on_boundaries`; `employee_without_salary_is_listed_and_not_summed`; `totals_never_mix_currencies` (un ARS y un UYU → dos subtotales, USD sumado); `monthly_payroll_follows_hires_and_exits`; `raises_exclude_hiring_salary_and_compute_percent` (100→110 ARS: 10,0 %; USD 100→105: 5,0 %); `by_position_uses_position_at_date`.
- [ ] **Step 2:** FAIL. **Step 3:** implementar (reusar `HeadcountReport.ExitDates`, `EmploymentPeriods`; puesto/área/sede a una fecha como `HeadcountReport`). **Step 4:** PASS.
- [ ] **Step 5: Commit** `feat: compensation report service`.

### Task 3: Pestañas de sueldos

**Files:** Create `Tabs/PayrollTab.razor`, `Tabs/PayrollTrendTab.razor`, `Tabs/RaisesTab.razor`, `Tabs/PayByPositionTab.razor`; Modify `Reports.razor` (cargar `CompensationReport` solo con `compensation.read`; pestañas "Nómina", "Masa salarial", "Aumentos", "Sueldos por puesto" solo con ese permiso), `ReportTabBase.cs` (`Compensation`), `README.md`. Test: `ReportsTests.cs`.

- [ ] **Step 1: Tests bUnit que fallan:** `payroll_tab_shows_totals_by_currency`; `compensation_tabs_hidden_without_compensation_read` (Review Focus 5).
- [ ] **Step 2:** FAIL. **Step 3:** implementar (números clave: total USD, subtotales por moneda, empleados sin sueldo; `LineChart` masa USD; `BarChart` promedio USD por puesto y aumento promedio por motivo; Excel). **Step 4:** 3 suites PASS + Release.
- [ ] **Step 5:** Verificación manual (cargar un sueldo en UYU a un empleado de Montevideo y verlo en Nómina).
- [ ] **Step 6: Commit** `feat: compensation reports screen` (+ README).
