# Ubicaciones de trabajo y feriados por ubicación — Diseño

**Fecha:** 2026-12-01 · **Fase:** S · **Estado:** aprobado por el usuario (2026-12-01)

## Intención

Algunos clientes tienen varias sedes, en distintos países, y empleados que trabajan en ellas o en forma remota desde otros países. Ejemplo real: sedes en Uruguay, Argentina y Nevis (St. Kitts y Nevis); empleados en Panamá, España, Argentina y Uruguay.

Hoy HumanFlow no sabe dónde trabaja nadie: el país está en la empresa (`Tenant.CountryCode`) y de él dependen todos los feriados y si se aplica la LCT. Para este cliente eso es incorrecto: un empleado de Montevideo no se rige por la LCT ni por los feriados argentinos.

**Por qué:** (1) saber dónde trabaja cada empleado; (2) que a cada uno se le apliquen los feriados del lugar que le corresponde, para que los días hábiles de licencias y vacaciones sean correctos.

## Objetivos

- Registrar las sedes de cada empresa (país, provincia/estado, ciudad, dirección).
- Asignar a cada empleado **un único lugar de trabajo que rige** sus feriados, con historial por fechas.
- Modalidad por empleado: **en una sede** o **remoto**. El remoto indica su país (y opcionalmente provincia/estado) y elige si sus feriados son los **de su propio país/provincia** o los **de una sede** de la empresa (decisión del usuario: elegible por empleado).
- Feriados por jurisdicción: cada feriado pertenece a un país y, opcionalmente, a una provincia/estado.
- La LCT y el convenio se aplican según el país que rige al empleado, no según el país del tenant.

## No objetivos (por ahora)

- Turnos, rotaciones o presencia por sede.
- Permisos o visibilidad restringidos por sede.
- Reportes/filtros avanzados por sede (solo un filtro simple en la lista de legajos).
- Legislación laboral de países distintos de Argentina (fuera de AR no hay advertencias, como hoy).
- Generadores automáticos de feriados para países distintos de Argentina y Uruguay (Panamá, St. Kitts y Nevis, España, etc. se evaluarán a futuro; mientras tanto, carga manual / "Copiar año anterior").
- Entidades legales/empleadores distintos dentro de un tenant, moneda o liquidación por país.
- Varias ubicaciones simultáneas por empleado (el usuario confirmó: una sola rige).

## Anti-objetivos

- **Romper a los clientes actuales:** un tenant con una sola sede en Argentina y legajos sin lugar asignado debe comportarse exactamente igual que hoy.
- **Recalcular el pasado con el lugar nuevo:** si alguien se muda de sede, las licencias anteriores se siguen calculando con los feriados del lugar vigente en su fecha.
- **Mezclar lugar con puesto:** un cambio de sede no es un cambio de puesto.

## Restricciones

- .NET 10, Blazor Server, EF Core, SQL Server. Tablas nuevas con `TenantId` → filtro global EF + agregarlas a `rls.TenantIsolation` en la migración (patrón de `PhaseR_EmployeeImport`).
- Soft delete (`IsDeleted`), `AuditableEntity`, UI en español.
- Geografía existente: `Country` (por tenant, con `IsoCode`), `City` (con `StateName` en texto, no hay entidad provincia), `Locality`.
- Países seleccionables: `TenantCountries` (ISO alfa‑2). Hoy no incluye Panamá (PA) ni St. Kitts y Nevis (KN): se agregan.
- Las reglas legales solo advierten y piden motivo (modo vigente desde Phase M).

## Enfoques considerados

| | Enfoque | Ventajas | Desventajas |
|---|---|---|---|
| **A (elegido)** | Entidades nuevas `WorkLocation` (sedes) y `EmployeeWorkplace` (historial del lugar del empleado). `Holiday` suma jurisdicción. Un servicio resuelve "empleado + fecha → jurisdicción". | Separa lugar de puesto; historial correcto; una sola regla de resolución reutilizable. | Dos tablas, migración y UI nuevas. |
| B | Agregar el lugar al historial de puesto (`PositionHistory`). | Reusa tabla y pantalla. | Un cambio de sede genera un "cambio de puesto" falso; motivos no encajan. |
| C | Solo el lugar actual en `Employee`, sin historial. | Lo más rápido. | Licencias pasadas se recalculan con feriados del lugar nuevo; art. 66 sin referencia. |

El usuario eligió **A**: el objetivo son los feriados, y estos dependen de dónde trabajaba la persona en cada fecha.

## Diseño

### Modelo

**`WorkLocation`** (Domain/Organization) — sede de la empresa. `ITenantScoped`.
- `Name` (requerido, único por tenant entre no borrados), `Code?`
- `CountryCode` (ISO alfa‑2, requerido), `StateName?` (provincia/estado/isla, ej. "Córdoba", "Nevis")
- `CityId?` (FK a `City`), `AddressStreet?`
- `IsActive` (las inactivas no se ofrecen para nuevas asignaciones pero siguen válidas en el historial)

**`EmployeeWorkplace`** (Domain/Employees) — período en que un lugar rige al empleado. `ITenantScoped`.
- `EmployeeId`, `StartDate`, `EndDate?` (misma convención que `PositionHistory`)
- `Mode`: `OnSite` | `Remote` (enum `WorkMode`)
- `OnSite`: `WorkLocationId` requerido.
- `Remote`: `CountryCode` requerido, `StateName?`, `CityId?`; `HolidaySource`: `Own` (su país/provincia) | `Location` (+ `HolidayLocationId` requerido).
- `Notes?`, `OverrideReason?` (motivo cuando hubo advertencia legal)
- Invariante: los períodos de un empleado no se superponen; el vigente tiene `EndDate = null`.

**`Holiday`** — suma jurisdicción:
- `CountryCode` (requerido tras la migración), `StateName?`.
- Un feriado sin `StateName` aplica a todo el país; con `StateName` aplica solo a esa provincia/estado.
- Unicidad: `(TenantId, CountryCode, StateName, Date)` entre no borrados (reemplaza la actual por `(TenantId, Date)`).
- `HolidayKind.Local` se mantiene para provincial/municipal; `Company` sigue siendo por país.

### Resolución de jurisdicción (dominio, sin base)

`WorkJurisdiction(CountryCode, StateName?)` y una función pura:

```
Resolve(workplace vigente en la fecha, sedes, país del tenant) → WorkJurisdiction
  OnSite                          → país y provincia de la sede
  Remote + HolidaySource=Own      → país y provincia del remoto
  Remote + HolidaySource=Location → país y provincia de la sede elegida (solo para feriados)
  sin workplace                   → (Tenant.CountryCode, null)   // compatibilidad
```

**Dos preguntas distintas:**
- *Feriados* → jurisdicción de feriados (la de arriba).
- *Ley laboral (LCT)* → país donde la persona **trabaja**: la sede (OnSite) o el país del remoto, aunque tome feriados de una sede. Ejemplo: remoto en Madrid que toma feriados de Montevideo → feriados de UY, ley de ES (sin advertencias).

Feriados que aplican a una jurisdicción: `IsDayOff && CountryCode == j.Country && (StateName == null || StateName == j.State)` (provincia comparada sin distinguir mayúsculas/acentos, con `EmployeeImport.Normalize`).

### Uso en cálculos

- `EmployeeDetail.razor`: deja de cargar todos los feriados del tenant; usa los días no hábiles del empleado resueltos por tramos (ver abajo). `_appliesLct` y las advertencias usan el país de trabajo del empleado **vigente a la fecha del hecho** (inicio de la licencia, fecha de egreso).
- `LeaveCompliance.Warnings` / `TerminationCompliance.Assess` reciben el país de trabajo del empleado en lugar del del tenant.
- `EmployeeImportService` (validación DNI/CUIL): sigue con el país del tenant (el import no asigna lugar en esta fase).
- **Feriados día por día:** el conjunto de días no hábiles de un empleado para un rango de fechas se arma por tramos: para cada período de `EmployeeWorkplace` que se cruza con el rango, se toman los feriados de su jurisdicción dentro de ese tramo (huecos sin período → país del tenant). Aplica a licencias que cruzan un cambio de lugar, al saldo de vacaciones y semestre trabajado (arts. 150/153) y a la liquidación. API sugerida: `NonWorkingDays(empleado, desde, hasta) → IReadOnlySet<DateOnly>`.
- **Días hábiles en cada licencia, para todos los países (decisión del usuario):** cada licencia del legajo muestra "X días corridos · Y días hábiles", descontando sábados, domingos y los feriados del lugar del empleado. Fuera de AR es el único efecto visible de los feriados; el saldo de vacaciones y las advertencias siguen siendo solo AR.
- **Carga automática de feriados argentinos** (`StartupInitializer.EnsureHolidaysAsync`, `TenantSetup`): se dispara si el tenant tiene alguna jurisdicción AR (país del tenant AR, alguna sede AR o algún remoto en AR), y el chequeo "año ya cargado" pasa a ser por país (`CountryCode == "AR"`), para que un feriado de otro país no bloquee la carga.

### Advertencias legales

- Al registrar un cambio de lugar para un empleado cuyo país de trabajo actual es AR: advertencia "Cambio del lugar de trabajo (art. 66 LCT): no puede alterar condiciones esenciales ni causar perjuicio material o moral" + motivo obligatorio (mismo patrón que licencias). No bloquea. La primera asignación (sin lugar previo) no advierte.
- No se agregan advertencias de otros países.

### Interfaz

**Datos maestros → pestaña "Ubicaciones"** (permiso de datos maestros existente):
```
Ubicaciones                                                        [+ Nueva ubicación]
Nombre                     País               Prov./Estado  Ciudad       Empleados  Estado
Montevideo – Casa central  Uruguay            Montevideo    Montevideo   12         Activa  [Editar] [Desactivar]
Buenos Aires               Argentina          CABA          CABA          8         Activa
Charlestown                San Cristóbal y N. Nevis         Charlestown   3         Activa
```
No se puede borrar una ubicación usada en algún historial (solo desactivar).

**Datos maestros → pestaña "Feriados"**: selector de país (y provincia opcional) arriba; la lista y el alta trabajan sobre ese país. Valor inicial: país del tenant. "Cargar feriados nacionales" solo aparece para AR. Nuevo: **"Copiar año anterior"** para el país seleccionado (copia nombre/tipo/fecha al año siguiente; el usuario corrige los móviles).

**Legajo → sección "Lugar de trabajo"** (junto a Puesto):
```
Lugar de trabajo                                         [Cambiar lugar]
Actual: Remoto desde España (Madrid) — feriados de: Montevideo – Casa central
Ley laboral aplicada: España (sin reglas cargadas)
Historial
01/03/2026 – …           Remoto · España · feriados de Montevideo – Casa central
15/01/2024 – 28/02/2026  Montevideo – Casa central
```
**Correcciones:** solo el último período se puede editar o borrar (botones en esa fila). Su fecha desde debe ser posterior a la del período anterior; borrar el último reabre el anterior (`EndDate = null`). Las correcciones no disparan la advertencia del art. 66 y registran un evento en la línea de tiempo.

**Primera asignación** de un legajo existente: la fecha desde propuesta es la fecha de ingreso (editable); si queda un hueco anterior, rige el país del tenant.

Formulario "Cambiar lugar": fecha desde, modalidad (En una sede / Remoto); si sede → selector de sedes activas; si remoto → país, provincia/estado, ciudad opcional, "Feriados: de su país / de una sede [selector]"; notas. Al guardar cierra el período vigente y abre uno nuevo. Permiso: el mismo que edita el puesto (`EmployeesManage`).

**Alta de legajo**: campo opcional "Lugar de trabajo" (sede o remoto + país). Si la empresa tiene exactamente una sede activa, viene preseleccionada.

**Lista de legajos**: columna/filtro "Ubicación" (nombre de la sede, o "Remoto · país").

**Tenants (admin)**: el país se mantiene, con ayuda "País por defecto: se usa para legajos sin lugar de trabajo asignado".

### Migración y compatibilidad

- `Holiday.CountryCode` se completa con el `CountryCode` del tenant (todos AR hoy); `StateName = null`.
- No se crean sedes ni historial automáticamente: los legajos sin lugar usan el país del tenant (comportamiento idéntico al actual).
- RLS: `WorkLocations` y `EmployeeWorkplaces` se agregan a `rls.TenantIsolation`.
- `TenantCountries`: agregar `("PA","Panamá")`, `("KN","San Cristóbal y Nieves")`.

### Generador de feriados de Uruguay (pedido del usuario: país principal)

`UruguayHolidays.Generate(year)` en Domain/Labor, análogo a `ArgentinaHolidays`, con botón "Cargar feriados nacionales" en la pestaña Feriados cuando el país seleccionado es UY, y carga automática (como AR) si el tenant tiene alguna jurisdicción UY.

Contenido según Ley 16.805 y Ley 17.414 (**verificar contra el texto legal y el calendario oficial del MTSS al implementar**; no confiar solo en resúmenes web):
- **Feriados no laborables pagos** (`National`, `IsDayOff = true`): 1/1, 1/5, 18/7, 25/8, 25/12.
- **Feriados laborables** (`NonWorkingDay`, `IsDayOff = false`, como los días no laborables optativos de AR): 6/1 Reyes; Carnaval (lunes y martes previos al Miércoles de Ceniza); Semana de Turismo (lunes a viernes de Semana Santa); 19/4 Desembarco de los 33 Orientales; 18/5 Batalla de Las Piedras; 19/6 Natalicio de Artigas; 12/10 Día de la Diversidad Cultural; 2/11 Difuntos.
- **Traslados** (Ley 17.414): 19/4, 18/5 y 12/10 que caen martes o miércoles pasan al lunes anterior; jueves o viernes, al lunes siguiente (confirmar excepciones, p. ej. si 19/4 cae en Semana de Turismo).
- El tenant puede marcar cualquiera como día libre (`IsDayOff`) si su convenio lo otorga, igual que hoy en AR.

### Línea de tiempo del legajo

Nuevo tipo de evento `workplace-changed`: "Lugar de trabajo: {antes} → {después}" (y motivo si hubo advertencia).

## Pruebas

- Dominio: resolución de jurisdicción (los 3 casos + sin workplace + fecha entre períodos), filtro de feriados por país/provincia (normalización de acentos), ley aplicada vs feriados en el remoto con sede, no superposición de períodos, advertencia art. 66 solo para AR y no en la primera asignación.
- Dominio: `UruguayHolidays.Generate` para al menos dos años (fijos, Carnaval/Turismo según Pascua, traslados de 19/4, 18/5 y 12/10 en cada día de la semana), contrastado con el calendario oficial.
- Dominio: días no hábiles por tramos (empleado que se muda a mitad de año suma feriados de cada lugar en su tramo; huecos → país del tenant); días hábiles de una licencia.
- Web (EF InMemory, como `EmployeeImportTests`): cambio de lugar cierra y abre períodos; editar/borrar solo el último; carga automática AR no bloqueada por feriados de otro país; feriados de UY no afectan a un empleado de AR y viceversa; tenant sin sedes se comporta como hoy.
- Navegador: crear sedes UY/AR/Nevis, asignar empleados (en sede, remoto propio, remoto con sede), cargar un feriado de Nevis y verificar que solo descuenta un día hábil en la licencia del empleado de Nevis (no en la de los demás); licencia de un empleado de AR sigue con advertencias LCT; uno de UY sin advertencias.

## Decidido por el usuario

- Propósito acotado: saber dónde trabaja cada uno y aplicar los feriados de su ubicación.
- Una sola ubicación rige a cada empleado.
- Remotos: elegible por empleado (feriados de su país o de una sede).
- Enfoque A.
- Fuera de AR, el efecto visible es "días hábiles" en cada licencia (opción 1); sin saldo de vacaciones genérico.
- Generador automático de feriados de Uruguay (país principal); otros países a futuro.

## Decisiones del diseñador (revisables)

- Historial con fechas de lugar de trabajo.
- La ley laboral sigue al país donde se trabaja, aunque los feriados se tomen de una sede.
- Provincia/estado como texto (`StateName`), consistente con `City.StateName`.
- Feriados resueltos día por día según el lugar vigente en cada fecha (también para vacaciones anuales y liquidación).
- Solo el último período del historial es editable/borrable; las correcciones no advierten art. 66.
- Primera asignación propone la fecha de ingreso.
- Carga automática de feriados AR según jurisdicciones AR del tenant; chequeo de año por país.
- País del tenant como valor por defecto para legajos sin lugar.
- Advertencia art. 66 LCT en cambios de lugar para empleados de AR.
- "Copiar año anterior" en Feriados para países sin generador.

## Dejado al builder

- Nombres exactos de propiedades/enums, ubicación de archivos y del servicio de resolución.
- Si `EndDate` es inclusivo o exclusivo: seguir la convención de `PositionHistory`.
- Si "Copiar año anterior" resulta mayor de lo previsto, puede quedar fuera y anotarse como pendiente.
