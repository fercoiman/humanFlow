# Ley laboral de Uruguay — Etapa A: licencias (Phase V) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans.

**Spec:** `docs/superpowers/specs/2026-12-03-uruguay-leaves-design.md` (reglas con fuentes MTSS/IMPO). Restricciones globales como fases anteriores: UI en español, solo advertir (nunca bloquear), Release sin errores, 3 suites verdes, sin push sin confirmación. **La LCT argentina no cambia de comportamiento** (sus tests existentes deben seguir verdes sin tocarlos).

## Rulings

- **R1** `LeaveType` suma `Adoption = 10, BloodDonation = 11, MedicalExam = 12, DisabilityCare = 13` (valores nuevos, los existentes no cambian). Etiquetas en `LeaveText.TypeName`: "Adopción", "Donación de sangre", "Exámenes médicos", "Cuidado por discapacidad". En Argentina no tienen plazo legal (`LegalDays` → null).
- **R2** `UruguayLeave` (Domain/Labor, estático, puro): `CountLeaveDays(from, toExclusive, nonWorking)` lunes a sábado sin feriados; `AnnualDaysBySeniority(DateOnly seniorityDate, int year)` = 20 + (años cumplidos al 31/12 ≥ 5 ? 1 + (años − 5) / 4 : 0); `AnnualEntitlement(seniority, employmentStart, year, extraDays)` (proporcional: meses completos desde el inicio hasta el 31/12 × 1,66, redondeado, si empezó después del 1/1; 0 si empezó después del año); `DefaultVacationYear(start) = start.Year − 1`; `StudyDays(int? weeklyHours)` (≤36 → 6, <48 → 9, si no 12; null = 48); `LegalDays(type, relation, weeklyHours)`; `VacationDaysTaken(records, year, nonWorking)`; `LeaveWarnings(LeaveContext c)`.
- **R3** `LeaveContext` suma `int? WeeklyHours`. `LeaveCompliance.Warnings` despacha "UY" → `UruguayLeave.LeaveWarnings`.
- **R4** `ILeaveLaw` (Domain/Labor): `string Name` ("LCT 20.744" / "Ley 12.590 y licencias especiales"), `int DefaultVacationYear(DateOnly start)`, `int VacationEntitlement(DateOnly? seniority, DateOnly? employmentStart, int year, IReadOnlySet<DateOnly> nonWorking, int extraDays)`, `int VacationDaysTaken(IEnumerable<LeaveRecord>, int year, IReadOnlySet<DateOnly> nonWorking)`, `int CountVacationDays(DateOnly from, DateOnly toExclusive, IReadOnlySet<DateOnly> nonWorking)`, `string VacationUnit` ("días corridos" / "días sin domingos ni feriados"). `LeaveLaws.For(string? country)` → AR/UY/null.

## Review Focus

1. Argentina: mismos avisos, saldo y textos que antes (tests existentes intactos).
2. Licencia anual uruguaya con un domingo y un feriado en el medio: no se cuentan; el sábado sí.
3. Ingreso en julio: proporcional (6 meses → 10 días), no 20.
4. Horas semanales vacías = 48 → 12 días de estudio.
5. Empleado uruguayo en el informe de vacaciones: ya no "Sin regla cargada".

### Task 1: Reglas uruguayas en el dominio

**Files:** Modify `Domain/Employees/EmployeeLeave.cs` (R1), `Domain/Labor/ArgentinaLct.cs` (`LeaveContext.WeeklyHours`, dispatch UY), `Web/Components/Pages/Employees/LeaveText.cs` (etiquetas); Create `Domain/Labor/UruguayLeave.cs`, `Domain/Labor/LeaveLaws.cs` (R4); tests `tests/HumanFlow.Tests/Labor/UruguayLeaveTests.cs`.

- [ ] Tests que fallan: `annual_leave_counts_saturdays_but_not_sundays_or_holidays` (Focus 2); `seniority_adds_one_day_at_five_years_then_every_four` (4 años → 20, 5 → 21, 8 → 21, 9 → 22, 13 → 23); `proportional_leave_for_partial_first_year` (Focus 3); `vacation_year_is_the_generation_year`; `study_days_by_weekly_hours` (30 → 6, 40 → 9, 48 → 12, null → 12; Focus 4); `special_leave_days` (paternidad 3, matrimonio 3, duelo 3, maternidad 84, adopción 42, donación 1, examen 1, discapacidad 10); `warnings`: excede días; licencia anual fuera del año siguiente; fraccionada con tramo < 10 días; estudio sin 6 meses / tramo > 3 días; segundo examen médico en el año; duelo de "Otro" familiar; `leave_laws_for_country` (AR/UY/null); `argentina_law_wrapper_matches_lct` (DefaultVacationYear y entitlement iguales a ArgentinaLct).
- [ ] FAIL → implementar → PASS (suite unitaria completa) → commit `feat: Uruguayan leave rules`.

### Task 2: Horas semanales, legajo e informe

**Files:** Modify `Domain/Employees/Employee.cs` (`int? WeeklyHours`), migración `PhaseV_WeeklyHours`, `Tabs/EmployeePersonalTab.razor` (campo "Horas semanales"), `Tabs/EmployeeLeavesTab.razor` (usar `ILeaveLaw` del país en saldo, período por defecto, días que corresponden con la ley UY, texto de días; pasa `WeeklyHours` al contexto), `EmployeeWorkplaceSection.razor` (texto de ley aplicada para UY), `Data/Reports/LeaveReport.cs` (saldo con `ILeaveLaw`), `AuditLabels.cs` ("WeeklyHours" → "Horas semanales"), `README.md`; tests `LeaveReportTests` (UY ya tiene regla, Focus 5) y bUnit `EmployeeLeavesTabTests` (aviso UY al pasarse de días).

- [ ] Tests que fallan → implementar → 3 suites PASS + Release → verificación manual (legajo de Montevideo) → commit `feat: Uruguayan leaves in employee file and reports`.
