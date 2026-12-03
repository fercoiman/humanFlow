# Informes etapa 4 — Reclutamiento y desempeño (Phase U4) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans.

**Spec:** `docs/superpowers/specs/2026-12-03-reports-recruitment-design.md`. Mismas restricciones globales que las etapas 1–3 (UI en español, `tenantId` explícito, Release sin errores, 3 suites verdes, sin push sin confirmación).

## Review Focus

1. Búsqueda sin fecha de apertura: no rompe ni entra al tiempo de contratación.
2. Contratado reingresado: el ingreso que cuenta es el posterior a la apertura de la búsqueda.
3. Período sin postulaciones: porcentajes 0, sin división por cero.
4. Evaluaciones en borrador: no cuentan en calificaciones, sí en cumplimiento.
5. Empleado dado de baja antes de fin de año: no figura como "sin evaluación".

### Task 1: Servicio `RecruitmentReport` + etiquetas

**Files:** Create `src/HumanFlow.Web/Data/Reports/RecruitmentReport.cs`; Modify `Components/Shared/RecruitmentLabels.cs` (`RequisitionStatus`, `CandidateSource`); test `tests/HumanFlow.Tests/Reports/RecruitmentReportTests.cs`.

**Produces:** records `RequisitionRow(Number, Title, Position, Unit, Status, OpenDate?, TargetDate?, ClosedDate?, Vacancies, Hired, DaysOpen?, Overdue)`, `TimeToHireRow(RequisitionNumber, Title, Position, Unit, EmployeeNumber, Name, OpenDate, HireDate, Days)`, `CountRow(Label, Count, Percent)`, `SourceRow(Source, Applications, Hired, HireRate)`, `UnitRatingRow(Unit, Reviews, Average)`, `MissingReviewRow(EmployeeNumber, Name, Unit, Position)`; `RecruitmentReport.LoadAsync(db, tenantId)` con `Requisitions(from, to)`, `TimeToHire(from, to)`, `Funnel(from, to)`, `Sources(from, to)`, `Rejections(from, to)`, `Ratings(year)`, `RatingsByUnit(year)`, `ReviewStatuses(year)`, `MissingReviews(year)`.

- [ ] Tests que fallan: `requisitions_overlapping_the_period_with_days_and_overdue`; `time_to_hire_uses_hire_after_opening` (reingreso, Focus 2; búsqueda sin apertura excluida, Focus 1); `funnel_and_sources_with_rates` y `empty_period_has_zero_percentages` (Focus 3); `rejections_grouped_by_reason`; `ratings_exclude_drafts_and_average_by_unit` (Focus 4); `missing_reviews_only_for_employees_active_at_year_end` (Focus 5).
- [ ] FAIL → implementar → PASS → commit `feat: recruitment and performance report service`.

### Task 2: Pestañas Búsquedas, Postulaciones y Desempeño

**Files:** Create `Tabs/RequisitionsTab.razor`, `Tabs/ApplicationsTab.razor`, `Tabs/PerformanceTab.razor`; Modify `Reports.razor` (cargar `RecruitmentReport`), `ReportTabBase.cs` (`Recruitment`), `README.md`; test `ReportsTests.cs`.

- [ ] Tests bUnit que fallan: `requisitions_tab_shows_time_to_hire`; `performance_tab_lists_missing_reviews`.
- [ ] FAIL → implementar (números clave, `BarChart` de calificaciones/fuentes/etapas, tablas, Excel) → 3 suites PASS + Release → verificación manual → commit `feat: recruitment and performance reports screen`.
