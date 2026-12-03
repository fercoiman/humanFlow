# Auditoría de operadores — Diseño

**Fecha:** 2026-12-03 · **Fase:** T · **Estado:** borrador para aprobación del usuario

## Intención

Un **ente externo audita a los operadores de RRHH**. Cuando encuentra un error (un sueldo mal cargado, una licencia aprobada por error, un legajo dado de baja), tiene que poder responder: **quién lo hizo, cuándo y qué había antes**. No es un control interno de RRHH: es evidencia ante un tercero, por lo que debe ser completa y los operadores no deben poder alterarla.

Hoy no es posible: los campos `CreatedByUserId`/`UpdatedByUserId` que heredan todas las entidades nunca se completan, y el historial del legajo (`EmployeeEvent`) es un relato sin autor que cubre solo legajos. Datos maestros, usuarios, roles, permisos, convenio, búsquedas y tenants no dejan rastro.

## Objetivos

- Registrar **automáticamente** cada alta, modificación y baja (lógica) de datos, con **usuario, fecha y hora, tenant, registro afectado y valor anterior → nuevo de cada campo cambiado**.
- **Inalterable:** ni la aplicación ni sus usuarios (incluido el administrador del tenant) pueden modificar ni borrar entradas; la base de datos lo impide.
- **Pantalla de auditoría** para un rol de solo lectura "Auditor" (y para administradores), con filtros por operador, legajo, tipo de dato, acción y período.
- **Exportación a Excel** (.xlsx) de lo filtrado, desde la misma pantalla. Cada exportación queda registrada en la auditoría.
- Completar de paso `CreatedByUserId`/`UpdatedByUserId` en todas las entidades.

## No objetivos

- Registrar consultas/lecturas (salvo las exportaciones de la auditoría).
- Historia hacia atrás: la auditoría arranca el día que se activa.
- Restaurar/deshacer cambios desde la auditoría.
- Protección contra el administrador de la base de datos (DBA): quien administra SQL Server puede deshabilitar un disparador. La garantía es contra la aplicación y sus usuarios.
- Retención/depuración: no se borra nunca (ver Riesgos).

## Anti-objetivos (fallaría aunque "funcione")

- Que un cambio de datos se guarde sin su entrada de auditoría, o viceversa.
- Que la auditoría filtre información de otro tenant.
- Que guarde secretos (hash de contraseña, tokens, sellos de seguridad).
- Que sea ilegible para el auditor: nombres técnicos en inglés o Guids sin traducir en los casos frecuentes.

## Decisiones del usuario

- Ente externo con **pantalla + rol Auditor + exportación** (opción C, "me cubre todos los casos posibles").
- **Camino 1:** registro dentro de la aplicación con candado en la base.

Propuestas aceptadas sin objeción en la conversación: el auditor está atado a un tenant y **ve montos** (sueldos, indemnizaciones) porque juzgar un error exige ver el número; operadores de RRHH no ven la auditoría; se registran cambios, no consultas (salvo exportaciones); no se borra nunca; sin historia hacia atrás.

## Enfoques considerados

1. **Interceptor de guardado en la aplicación + disparador de inmutabilidad (elegido).** Un `SaveChangesInterceptor` recorre el ChangeTracker y agrega las entradas de auditoría en el mismo `SaveChanges` (misma transacción). Conoce al operador real, se escribe una vez para todas las tablas, se prueba con los tests existentes (InMemory y LocalDB).
2. **Disparadores en cada tabla.** Captura cambios hechos fuera de la aplicación, pero exige mantener ~30 disparadores con cada migración, pasar el usuario por SESSION_CONTEXT y es difícil de probar.
3. **CDC / SQL Server Audit.** Descartado: no conoce al operador de RRHH (ve solo la conexión de la aplicación) y depende de la edición/servidor.

## Diseño

### Dato: `AuditEntry` (Domain/Auditing)

No hereda `AuditableEntity` (no tiene baja lógica ni "modificado por": es inmutable). Implementa `ITenantScoped`.

| Campo | Contenido |
|---|---|
| `Id` | Guid |
| `TenantId` | tenant afectado (ver "Tenant de cada entrada") |
| `OccurredAt` | `DateTimeOffset` UTC, uno por `SaveChanges` |
| `UserId` | operador; null = proceso del sistema |
| `UserName` | email/nombre del operador **copiado al momento** (si luego se renombra o archiva, la entrada sigue legible) |
| `Action` | `Created`, `Updated`, `Deleted` (baja lógica: `IsDeleted` false→true), `Restored` (true→false), `Exported` |
| `EntityType` | nombre CLR de la entidad (p. ej. `SalaryHistory`) |
| `EntityId` | id del registro (string, para cubrir claves no Guid de Identity) |
| `EmployeeId` | Guid? — el legajo relacionado si la entidad lo tiene (`Employee.Id` o propiedad `EmployeeId`), para filtrar "todo lo que tocó el legajo X" |
| `Summary` | texto corto legible (p. ej. "EMP-0012 Ana Paz", nombre de la sede) calculado al guardar |
| `Changes` | JSON: lista de `{ field, old, new }`; en `Created` solo `new`, en `Deleted` vacío |

Índices: `(TenantId, OccurredAt)`, `(TenantId, EmployeeId)`, `(TenantId, UserId)`. Política RLS `rls.TenantIsolation` igual que las demás tablas (el test de cobertura RLS existente lo exige).

### Captura (Web/Data/AuditInterceptor)

- `SaveChangesInterceptor` registrado junto al `TenantSessionContextInterceptor`. En `SavingChanges[Async]`:
  - completa `CreatedByUserId`/`CreatedAt` en `Added` y `UpdatedByUserId`/`UpdatedAt` en `Modified` de `AuditableEntity`;
  - por cada entrada `Added`/`Modified` (con algún campo realmente distinto) de las entidades auditadas, agrega un `AuditEntry`.
- **Quién es el operador:** `ApplicationDbContext` gana `SetActor(string userId, string userName)`, que `CurrentUserService` llama junto a `SetTenant`. Las páginas de cuenta (login, cambio de contraseña) que no pasan por `CurrentUserService` registran como actor al propio usuario afectado si no hay otro. Sin actor = "Sistema" (inicializador, importaciones de sistema).
- **Campos excluidos de los diffs:** `CreatedAt`, `CreatedByUserId`, `UpdatedAt`, `UpdatedByUserId`, `ConcurrencyStamp`, `AccessFailedCount`, `NormalizedEmail`, `NormalizedUserName`.
- **Campos secretos:** `PasswordHash`, `SecurityStamp` → se registran como `"(cambió)"`, nunca el valor.
- **Entidades no auditadas:** `AuditEntry`, `EmployeeEvent` (relato derivado de cambios ya auditados), `EmployeeNumberSequence` (contador), tablas auxiliares de Identity (logins externos, tokens, llaves de acceso, claims). `ApplicationUser` **sí** se audita.
- **Tenant de cada entrada:** el `TenantId` de la entidad si es `ITenantScoped`; `Tenant` → su propio `Id`; `ApplicationUser` → su `TenantId`; entidades globales (`PermissionDefinition`) → `Guid.Empty`, visibles solo al administrador global.
- Valores: se serializan como texto invariante (fechas ISO, decimales con punto, enums por nombre).

### Inmutabilidad

Migración con un disparador `INSTEAD OF UPDATE, DELETE` en `AuditEntries` que hace `THROW` con mensaje en español. Además el interceptor rechaza cualquier `AuditEntry` en estado `Modified`/`Deleted` (falla rápido también en InMemory).

### Permiso y rol

- Nuevo permiso `audit.read` ("Ver auditoría", módulo "Auditoría", no es de gestión) en `Permissions.All`.
- Los administradores (global y del tenant) lo tienen implícitamente, como todos los permisos.
- El tenant crea un rol "Auditor" con solo `audit.read` desde la pantalla de roles existente; el inicializador crea ese rol por defecto en los tenants nuevos y en el demo.
- Ver la auditoría **no** exige `compensation.read`: el auditor ve los montos (decisión).

### Pantalla `/audit` ("Auditoría", en el menú solo con `audit.read`)

- Filtros: período (desde/hasta, por defecto últimos 30 días), operador, legajo (búsqueda por número/nombre), tipo de dato, acción.
- Tabla paginada, más reciente primero: fecha y hora · operador · acción · tipo de dato · registro (Summary) · cambios ("Sueldo básico: 850.000 → 85.000", uno por línea).
- Nombres legibles en español: tipo de dato (las ~30 entidades) y campos frecuentes; si falta traducción, se muestra el nombre técnico. Ids de legajo, puesto, área y sede en los cambios se muestran por nombre al mostrar (si el registro ya no existe, el Guid).
- Botón **Exportar a Excel**: mismas columnas y filtros, con ClosedXML (ya está en el proyecto); registra una entrada `Exported` con los filtros usados.
- Desde el legajo: enlace "Ver auditoría de este legajo" para quien tenga `audit.read`.

## Pruebas

- Unitarias (InMemory): alta/modificación/baja/restauración generan la entrada correcta; diff solo de campos cambiados; secretos enmascarados; campos excluidos; actor y "Sistema"; `CreatedBy/UpdatedBy` completados; entidad no auditada no genera entrada; modificar/borrar un `AuditEntry` falla.
- Integración (LocalDB): el disparador impide UPDATE/DELETE por SQL directo; RLS aísla `AuditEntries` entre tenants; el cambio y su auditoría son atómicos.
- Componentes (bUnit): pantalla con y sin `audit.read`; filtros por legajo; exportación genera entrada `Exported`.

## Riesgos y lo que queda al implementador

- **Volumen:** una importación de 500 legajos genera ≥500 entradas; aceptable. Sin depuración por ahora; si crece, se evaluará archivo histórico (no borrado).
- **Ruido de Identity:** inicios de sesión actualizan `AspNetUsers` (contadores, bloqueo). Los campos de ruido están excluidos; si una modificación queda sin campos distintos, no se registra.
- Qué campos traducir en la primera versión, formato exacto de montos y paginación: a criterio del implementador.
