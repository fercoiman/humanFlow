# Informes etapa 3 — Sueldos y compensaciones — Diseño corto

**Fecha:** 2026-12-03 · **Fase:** U3 · **Estado:** borrador para aprobación · **Base:** `2026-12-03-reports-design.md`

## Para qué

Gestión interna (y eventualmente organismo fiscal / auditoría): cuánto cuesta la nómina, cómo evoluciona, cuánto y por qué aumentaron los sueldos, y cómo se comparan los sueldos de un mismo puesto (equidad, planificación de contrataciones).

## Decisiones del usuario

- Cuatro informes: **Nómina a una fecha · Evolución de la masa salarial · Aumentos de un período · Sueldos por puesto**.
- **Opción C:** cada tabla y total en **ARS y USD**; gráficos en **USD**.

## Enfoque

Uno solo sensato: **cuatro pestañas más en `/reports`**, con un servicio `CompensationReport` (foto del tenant: legajos, períodos de empleo, historial de puestos, lugares de trabajo, historial de sueldos) que calcula en memoria, igual que las etapas 1 y 2. Reutiliza `EmploymentPeriods`, la resolución de puesto/área/sede a una fecha de `HeadcountReport`, `BarChart`/`LineChart` y `ReportExport`.

## Reglas

- **Sueldo vigente en una fecha:** el último cambio de sueldo no borrado con fecha de vigencia ≤ esa fecha. Los montos ARS y USD son los equivalentes **guardados al cargar cada sueldo** (tipo de cambio de ese día); la pantalla lo aclara.
- **Nómina a una fecha:** activos en esa fecha (períodos de empleo) con su sueldo vigente; los que no tienen sueldo cargado se listan como "Sin sueldo cargado" y no suman.
- **Masa salarial mensual:** suma de los sueldos vigentes al último día de cada mes de los activos ese día; 12 meses cerrados (como rotación y ausentismo).
- **Aumentos:** cambios con vigencia dentro del período, excluyendo el sueldo de ingreso; porcentaje respecto del sueldo anterior del mismo legajo, en ARS y en USD. Promedio por motivo.
- **Sueldos por puesto:** activos a una fecha agrupados por el puesto que tenían en esa fecha: cantidad, mínimo, promedio y máximo en ARS y USD.

## Moneda: pesos uruguayos (decisión del usuario)

- El sueldo pasa de "ARS o USD" a **moneda ARS, USD o UYU** (`Currency`). Migración: `IsUSD = 1 → USD`, resto `ARS`; sin pérdida de datos.
- **Moneda local** del empleado = la del país cuya ley lo rige a la fecha de vigencia (AR → ARS, UY → UYU; otros → ARS por ahora). El formulario ofrece moneda local o USD.
- El tipo de cambio es **moneda local por dólar**. Se guardan el **monto en moneda local** (`GrossAmountLocal`, antes `GrossAmountARS`) con su `LocalCurrency`, y el **equivalente en USD**.
- La liquidación por despido (solo Argentina) usa el monto local de los sueldos en ARS.
- **Informes (opción C ajustada):** cada empleado en moneda local y USD; total general en USD y **subtotales por moneda local** (no se suman pesos argentinos con uruguayos); gráficos en USD.

## Permiso

Las cuatro pestañas solo aparecen y cargan datos con **"Ver informes" y "Ver compensaciones"**; ambos se verifican en el servidor al cargar y al exportar.

## Decisiones del implementador (para revisar)

- Las correcciones (motivo "Corrección") cuentan como aumento en la pestaña de aumentos, marcadas con su motivo, para que el auditor las vea.

## Pruebas

Unitarias del servicio (InMemory): sueldo vigente en bordes de fecha; empleado sin sueldo; masa mensual con alta y baja en el año; aumento con porcentaje en ARS y USD y exclusión del ingreso; bandas por puesto a una fecha pasada. bUnit: pestañas visibles con ambos permisos y ocultas sin "Ver compensaciones". Verificación manual en la app.
