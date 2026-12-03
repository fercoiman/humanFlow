# Ley laboral de Uruguay — Etapa A: licencias — Diseño

**Fecha:** 2026-12-03 · **Fase:** V · **Estado:** borrador para aprobación del usuario

## Intención

Los empleados regidos por la ley uruguaya (lugar de trabajo en Uruguay) hoy no tienen ninguna regla: no reciben avisos al cargar licencias y su saldo de vacaciones figura "Sin regla cargada". Esta etapa agrega las **licencias** de la legislación uruguaya con el mismo criterio que la LCT argentina: **solo advertir, nunca bloquear**; el convenio puede mejorar los mínimos. La desvinculación (despido común y especiales) es la etapa B, más adelante.

## Decisiones del usuario

- Empezar por licencias (etapa A).
- **Horas semanales en el legajo (opción A)**: el sistema calcula los días de estudio (6, 9 o 12) según la jornada; por defecto, jornada completa (48 horas).

## Reglas (verificadas en MTSS e IMPO, 2026-12-03)

Fuentes: [MTSS – Régimen de licencia](https://www.gub.uy/ministerio-trabajo-seguridad-social/institucional/derecho-laboral-uruguayo/regimen-licencia), [IMPO – Licencias especiales](https://www.impo.com.uy/licenciasespeciales/), [MTSS – Preguntas frecuentes](https://www.gub.uy/ministerio-trabajo-seguridad-social/institucional/preguntas-frecuentes/materia-laboral).

**Licencia anual (Ley 12.590):**
- 20 días mínimo; se computan **excluidos domingos y feriados** (los sábados cuentan; Decreto 497/78).
- Antigüedad: +1 día al quinto año y +1 cada 4 años después, sin tope.
- Se genera con un año de trabajo y se goza **dentro del año siguiente**. El período vacacional es el **año en que se generó** (licencia del año N, gozada en N+1).
- Menos de un año en el año de generación: proporcional, **1,66 días por mes trabajado** hasta el 31/12.
- Fraccionamiento solo por convenio colectivo: **dos períodos**, el menor **no inferior a 10 días**.
- Días adicionales del convenio del tenant (`ExtraVacationDays`) se suman, como en Argentina.

**Licencias especiales:**

| Tipo | Corresponde | Norma |
|---|---|---|
| Estudio | 6 días/año hasta 36 h semanales, 9 hasta menos de 48 h, 12 con 48 h; en tramos de hasta 3 días (incluido el examen); requiere más de 6 meses de antigüedad | Ley 18.458 |
| Paternidad | 3 días a cargo del empleador (día del nacimiento y los dos siguientes); el subsidio del BPS (14 días; 17 desde 01/01/2026) es aparte | Ley 18.345 / Ley 19.161 |
| Maternidad | 12 semanas (6 antes del parto, 6 después) | Decreto-Ley 15.084 |
| Adopción | 6 semanas | IMPO |
| Matrimonio | 3 días | Ley 18.345 art. 6 |
| Duelo | 3 días hábiles: padres, hijos, cónyuge/concubino, hermanos (incluye adoptivos) | Ley 18.345 art. 7 |
| Donación de sangre | 1 día | Ley 16.168 |
| Exámenes médicos (PAP, mamografía y otros del MSP) | 1 día al año | Ley 17.242 |
| Cuidado por discapacidad | 10 días/año para controles de un hijo con discapacidad | Ley 18.345 art. 10 |

## Diseño

- **Ley de licencias por país:** interfaz `ILeaveLaw` (dominio) con `ArgentinaLeaveLaw` (envuelve la LCT actual, sin cambiar su comportamiento) y `UruguayLeaveLaw`; `LeaveLaws.For(country)` devuelve la del país o null. La pestaña Licencias del legajo, el texto de saldo y el informe de saldo de vacaciones usan la ley del empleado en vez de llamar a la LCT directamente.
- **Tipos de licencia nuevos** (sirven a los dos países; la LCT no les asigna plazo): Adopción, Donación de sangre, Exámenes médicos, Cuidado de familiar con discapacidad.
- **Horas semanales:** `Employee.WeeklyHours` (entero, opcional; vacío = 48). Se edita en Datos personales.
- **Avisos Uruguay:** pasa los días que corresponden; licencia anual fuera del año siguiente al de generación; fraccionamiento en más de dos partes o con una parte menor a 10 días; estudio sin 6 meses de antigüedad o con tramo de más de 3 días; examen médico más de una vez en el año; duelo de un familiar no comprendido.
- **Informe de saldo de vacaciones:** los empleados de Uruguay pasan a tener "corresponden/pendientes" (días de licencia uruguayos: sin domingos ni feriados).

## No objetivos

- Desvinculación, indemnizaciones, despidos especiales (etapa B).
- Salario vacacional y aguinaldo (cálculo de haberes).
- Subsidios del BPS (paternidad extendida, maternidad): se informan como nota, no se calculan.
- Licencia de 96 horas por familiar con discapacidad o enfermedad terminal (se mide en horas): queda para más adelante.

## Decisiones del implementador (para revisar)

- Proporcional de menos de un año: meses completos trabajados × 1,66, redondeado al entero más cercano.
- Antigüedad para la licencia: años cumplidos al 31/12 del año de generación, desde la antigüedad reconocida.
- Horas semanales vacías se toman como 48 (jornada completa).
