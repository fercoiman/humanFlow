# Informes — Diseño

**Fecha:** 2026-12-03 · **Fase:** U (etapa 1: Dotación) · **Estado:** borrador para aprobación del usuario

## Intención

Información de **gestión interna, al día en cualquier momento**, para entender el tamaño de los equipos, detectar cambios y planificar contrataciones. Algunos informes también pueden pedirlos el **organismo fiscal** o la **auditoría externa**, así que todos se pueden entregar como archivo.

Pedido del usuario (familias de informes): activos; bajas del último mes; empleados por sede; empleados por área; reclutamiento (eficiencia, tiempo de contratación); desempeño; rotación; sueldos y compensaciones; antigüedad; licencias y vacaciones.

## Decisiones del usuario

- **Forma (opción C):** todos los informes como **tabla con filtros + "Exportar a Excel"**, con 3–4 números clave arriba; **gráficos** donde importa la tendencia (dotación y rotación en el tiempo, barras por área, torta por sede).
- **Gráficos propios en SVG** (componentes Blazor), sin librerías JavaScript.
- **Por etapas**, cada una usable sola: 1 Dotación (activos, bajas, por sede/área, rotación, antigüedad) · 2 Licencias y vacaciones · 3 Sueldos y compensaciones · 4 Reclutamiento y desempeño. **Este diseño detalla la etapa 1**; las otras tendrán su propio diseño corto.

Propuestas aceptadas sin objeción: permiso nuevo "Ver informes" (admins, Analista RRHH y Auditor por defecto; sueldos además exige compensaciones); "activo a una fecha" elegible (por defecto hoy); rotación anual = bajas de 12 meses / dotación promedio.

## Objetivos (etapa 1)

- Sección **Informes** (`/reports`) en el menú, con una pestaña por informe.
- **Activos a una fecha** (por defecto hoy, elegible hacia atrás): número de legajo, nombre, puesto, área, sede/modalidad, fecha de ingreso, antigüedad. Filtros: sede, área, puesto. Números clave: total activos, altas y bajas del mes.
- **Bajas de un período** (por defecto el último mes): legajo, nombre, puesto, área, sede, fecha de egreso, tipo de egreso, antigüedad al egreso.
- **Dotación por sede y por área** a una fecha: tabla con cantidad y porcentaje + **barras** (área) y **torta** (sede); **evolución mes a mes** de los últimos 12 meses en **línea**.
- **Rotación**: anual móvil y por mes de los últimos 12 meses (bajas / dotación promedio), separada en voluntaria e involuntaria según el tipo de egreso; **línea** de la tasa mensual.
- **Antigüedad** por rangos (<1, 1–3, 3–5, 5–10, >10 años) a una fecha: tabla + barras; usa la fecha de antigüedad reconocida (`EffectiveSeniorityDate`).
- **Exportar a Excel** en cada pestaña: lo filtrado, con encabezados en español y fecha de corte en el nombre del archivo.

## No objetivos (etapa 1)

- Etapas 2–4 (licencias, sueldos, reclutamiento, desempeño).
- Informes programados o enviados por mail; PDF.
- Formatos oficiales de organismos (p. ej. libro de sueldos digital): se evaluarán cuando el organismo pida uno concreto.
- Gráficos interactivos complejos (zoom, filtros desde el gráfico).

## Anti-objetivos

- Que un número de un informe no coincida con la tabla que lo explica (todo sale de la misma consulta).
- Que "activos al 31/12" cambie según la fecha en que se consulta: depende de los datos históricos, no del estado actual.
- Que se vea información de otro tenant, o montos sin permiso de compensaciones (no aplica en etapa 1: no hay montos).

## Enfoques considerados

1. **Pantalla `/reports` + servicios de consulta + gráficos SVG propios (elegido).** Reusa el patrón de la auditoría (consulta → filas en español → pantalla y .xlsx con ClosedXML). Gráficos como componentes Blazor que dibujan SVG con los colores del sitio; se prueban con bUnit.
2. **Librería JS de gráficos (Chart.js).** Descartada por el usuario: dependencia externa, interop frágil, no testeable con bUnit.
3. **Herramienta externa de BI (Power BI, etc.).** Fuera de alcance: requiere exponer la base y duplicar reglas (RLS, períodos de empleo).

## Diseño

### Permiso

- `reports.read` ("Ver informes", módulo "Informes", lectura) en `Permissions.All`. Por defecto: Administrador RRHH (todos), Analista RRHH (todo salvo compensaciones y auditoría → lo recibe), Auditor (todos los de lectura → lo recibe). Backfill en el arranque para roles de sistema existentes (como `audit.read`).

### Cálculo: períodos de empleo

La pieza central es **saber quién estaba activo en una fecha dada**, también en el pasado y con reingresos (mismo legajo, `RehirePolicy`). Se construye un servicio puro de dominio `EmploymentPeriods` que, a partir del legajo, sus `TerminationRecord` (fechas de egreso) y sus eventos de alta/reingreso, devuelve los tramos `[inicio, fin]`. "Activo en D" = algún tramo contiene D, excluyendo borradores y legajos dados de baja lógica. Puesto/área en D: `PositionHistory`; sede/modalidad en D: `EmployeeWorkplace` (ya existe `WorkplaceService.CurrentByEmployeeAsync`).

**A confirmar por el implementador:** de dónde sale el inicio de un tramo anterior a un reingreso (eventos `EmployeeEvent` de alta/reingreso, o fecha de ingreso original). Si no se puede reconstruir para datos viejos, el tramo anterior arranca en la fecha de alta del legajo y se documenta.

### Decisiones del implementador (para revisar)

- **En licencia cuenta como activo** (sigue empleado); la tabla de activos muestra la columna "En licencia" para distinguirlo.
- **Clasificación de egresos para la rotación:** voluntaria = Renuncia, Abandono; involuntaria = Despido, Despido con causa; otras = Jubilación, Mutuo acuerdo, Fin de contrato. La tasa total incluye las tres.

### Pantalla

- `/reports`, `[Authorize(perm:reports.read)]`, pestañas: Activos · Bajas · Por sede y área · Rotación · Antigüedad.
- Cada pestaña: filtros arriba (fecha de corte o período; sede, área, puesto donde aplique), 3–4 números clave, gráfico (si corresponde), tabla, botón "Exportar a Excel".
- Componentes SVG reutilizables: `BarChart`, `LineChart`, `PieChart` (accesibles: `<title>` por elemento, valores en texto, paleta del sitio; sin JS).

### Exportación

ClosedXML (ya en el proyecto), una hoja por informe, fila de título con fecha de corte y filtros, mismo orden de columnas que la pantalla. Reutiliza `hfDownloadFile`. No se registra en la auditoría (no es la auditoría; los informes no modifican datos).

## Pruebas

- Dominio (unitarias): `EmploymentPeriods` con alta simple, baja, reingreso, baja y reingreso el mismo mes, borrador, baja lógica; "activo en D" en bordes (día de ingreso, día de egreso).
- Consultas (InMemory): activos a una fecha pasada vs. hoy; bajas del período; dotación por sede/área a una fecha (usa historial, no el valor actual); rotación con valores conocidos; rangos de antigüedad con fecha reconocida.
- Exportación: encabezados y filas.
- Componentes (bUnit): pestañas con y sin permiso; gráfico SVG con N barras y etiquetas.

## Riesgos y lo que queda al implementador

- **Datos históricos incompletos** antes de la Fase H (historial de puestos/sedes cargado después): para fechas viejas, puesto/área/sede pueden caer al valor actual o "Sin asignar"; se muestra así, sin inventar.
- **Rendimiento:** tenants chicos/medianos; cálculos en memoria por tenant. Si crece, se materializan cortes mensuales.
- Paleta exacta, tamaños de gráfico, formato de porcentajes: a criterio del implementador, dentro del sistema de diseño.
