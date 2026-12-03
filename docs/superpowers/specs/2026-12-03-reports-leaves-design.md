# Informes etapa 2 — Licencias y vacaciones — Diseño corto

**Fecha:** 2026-12-03 · **Fase:** U2 · **Estado:** borrador para aprobación · **Base:** `2026-12-03-reports-design.md` (forma, permiso "Ver informes", gráficos SVG, Excel)

## Para qué

Gestión interna (y eventualmente auditoría): saber **quién está ausente** para planificar coberturas, **cuántas vacaciones quedan pendientes** (planificación y vacaciones acumuladas) y **cuánto ausentismo hay** por tipo, área y sede.

## Decisiones del usuario

- Los tres informes: Ausentes · Saldo de vacaciones · Ausentismo.
- **Opción A:** saldo de vacaciones solo con regla legal cargada (Argentina, LCT + días extra del convenio). Empleados regidos por otro país muestran los días tomados y "Sin regla cargada" en lo que corresponde. No se agrega ninguna regla de Uruguay (ítem 9 postergado).

## Enfoque

Uno solo sensato: **tres pestañas más en `/reports`**, con un servicio `LeaveReport` que carga una foto del tenant (legajos, períodos de empleo de la etapa 1, licencias, lugares de trabajo, sedes, feriados no hábiles, convenio) y calcula en memoria. Reutiliza `EmploymentPeriods`, `EmployeeCalendar` (días hábiles por lugar de trabajo), `ArgentinaLct.VacationEntitlement`/`VacationDaysTaken`, `BarChart`/`LineChart`, `ReportExport`.

## Informes

1. **Ausentes** en un período (por defecto hoy–hoy): legajo, nombre, área, sede, tipo, desde, regreso (o regreso previsto), días hábiles dentro del período. Filtro por tipo. Números: ausentes hoy/período, de vacaciones, por enfermedad, otras.
2. **Saldo de vacaciones** por período vacacional (por defecto el vigente: `DefaultVacationYear(hoy)`): legajo, nombre, área, sede, antigüedad, corresponden, tomados, pendientes. Solo activos en algún momento del período. "Sin regla cargada" cuando la ley del lugar de trabajo al 31/12 del período no es AR. Días **corridos** (como la LCT y como ya los cuenta el legajo). Números: pendientes totales, empleados con saldo pendiente, empleados sin regla. Gráfico: barras de pendientes por área.
3. **Ausentismo** de los últimos 12 meses cerrados (como la rotación): por mes, días hábiles perdidos por tipo y tasa = días hábiles de licencia (sin vacaciones) / días hábiles posibles de los activos del mes × 100. Por área y sede para el período elegido. Gráficos: línea de la tasa mensual; barras de días por tipo.

## Decisiones del implementador (para revisar)

- **Ausentismo excluye vacaciones** (son planificadas); incluye enfermedad, maternidad/paternidad, estudio, matrimonio, duelo, sin goce y otras. Enfermedad se muestra también aparte.
- Licencia abierta sin regreso: cuenta hasta el regreso previsto, o hasta la fecha de corte si no hay previsto.
- Días hábiles por empleado con los feriados de su lugar de trabajo en cada fecha (mismo cálculo que el legajo).

## Pruebas

Unitarias del servicio (InMemory): ausentes en bordes (día de regreso no cuenta); saldo AR por antigüedad + convenio y tomados por período; empleado UY → "Sin regla cargada"; ausentismo con feriados que no cuentan y vacaciones excluidas; mes sin dotación → 0. bUnit: las tres pestañas renderizan; filtro por tipo. Verificación manual en la app.
