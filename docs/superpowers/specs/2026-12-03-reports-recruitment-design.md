# Informes etapa 4 — Reclutamiento y desempeño — Diseño corto

**Fecha:** 2026-12-03 · **Fase:** U4 · **Base:** `2026-12-03-reports-design.md` · **Aprobado por el usuario:** los cinco informes ("por ahora está bien así; luego agregaremos más informes").

## Para qué

Evaluar la eficiencia de los procesos de selección (tiempo de contratación, embudo, fuentes) y el desempeño (distribución de calificaciones y cumplimiento de evaluaciones), para la gerencia.

## Informes

1. **Búsquedas** en un período (abiertas en algún momento): número, título, puesto, área, estado, apertura, fecha objetivo, cierre, vacantes, contratados, días abierta, vencida (pasó la fecha objetivo sin cubrir las vacantes).
2. **Tiempo de contratación**: por cada contratado con ingreso en el período, días desde la apertura de la búsqueda hasta su ingreso; promedio general y por área y puesto.
3. **Embudo y fuentes** de las postulaciones del período: cantidad por etapa actual y porcentaje, conversión a contratado, contratados por fuente del candidato y tasa, motivos de rechazo.
4. **Calificaciones de desempeño** de un año: distribución por calificación (1 a 5) y promedio por área (sin borradores).
5. **Cumplimiento de evaluaciones** de un año: borradores, completadas, notificadas, y activos sin evaluación ese año.

## Decisiones (del implementador, para revisar)

- **No** se incluye el tiempo por etapa: hoy solo se guarda la etapa actual y los cambios de etapa solo están en la auditoría desde la Fase T.
- Tres pestañas: **Búsquedas** (1 y 2), **Postulaciones** (3), **Desempeño** (4 y 5). Permiso "Ver informes" (no se muestran datos personales de candidatos, solo cantidades; los contratados ya son empleados).
- Fecha de ingreso del contratado: inicio del primer período de empleo que empieza en o después de la apertura de la búsqueda (contempla reingresos); si no hay, su fecha de ingreso.
- Motivos de rechazo: texto libre agrupado tal como se cargó (sin distinguir mayúsculas ni espacios); vacío = "Sin motivo".
- Área de cada evaluado: la del empleado a fin del año (o hoy si es el año en curso), como en dotación.
- Etiquetas de estado de búsqueda y de fuente del candidato pasan a `RecruitmentLabels` (hoy están repetidas como métodos privados).
