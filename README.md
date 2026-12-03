# HumanFlow

HRMS (Human Resources Management System) multi-tenant construido con **.NET 10** y **Blazor Server**. Cubre el ciclo de vida del empleado, evaluaciones de desempeño, reclutamiento, datos maestros de geografía y compensaciones.

> Este README se va actualizando a medida que se agregan nuevas funcionalidades. La sección [Funcionalidades](#funcionalidades) refleja el estado actual del proyecto fase por fase.

## Stack tecnológico

- **.NET 10** / **C# 13**
- **Blazor Server** (`@rendermode InteractiveServer`)
- **Entity Framework Core 10** + **SQL Server** (LocalDB en desarrollo)
- **ASP.NET Core Identity** con login externo (Microsoft / Google) opcional
- Dos proyectos: `Domain` (reglas sin dependencias) → `Web` (UI, datos y servicios)

## Estructura del proyecto

```
HumanFlow.slnx
src/
  HumanFlow.Domain/          Entidades, enums y reglas puras (LCT, feriados, lugares de trabajo...)
  HumanFlow.Web/             Blazor Server: páginas, DbContext, migraciones, servicios (Data/*Service.cs)
tests/
  HumanFlow.Tests/             Pruebas unitarias (sin base o con EF en memoria)
  HumanFlow.IntegrationTests/  Pruebas contra SQL Server real: migraciones, Row-Level Security, numeración
  HumanFlow.ComponentTests/    Pruebas de pantallas con bUnit (permisos, validaciones, flujos)
docs/                        Specs y planes de implementación
```

Las reglas de negocio puras viven en `HumanFlow.Domain` (testeables sin base). El acceso a datos usa `ApplicationDbContext` (EF Core) desde las páginas y los servicios de `HumanFlow.Web/Data`. `GET /health` informa el estado de la base.

## Funcionalidades

| Fase | Contenido | Estado |
|------|-----------|--------|
| A | Ciclo de vida del empleado (alta, legajo, estados) + design system | ✅ |
| B | Evaluaciones de desempeño (performance reviews) | ✅ |
| C | Pipeline de reclutamiento completo (requisiciones, candidatos, postulaciones, entrevistas) | ✅ |
| D | Datos maestros de geografía (País → Ciudad → Localidad) e integración en Legajo/Contactos | ✅ |
| E | Historial de compensaciones (salarios) | ✅ |
| F | Licencias y ausencias | ⏳ Pendiente |
| G | Documentación del empleado | ⏳ Pendiente |
| H | Dashboard | ⏳ Pendiente |
| I | Reportes y exportación | ⏳ Pendiente |

### Módulos disponibles hoy

- **Legajos** (`/employees`) — alta y ficha de empleados, datos personales, domicilio y lugar de nacimiento (con selects geográficos en cascada País → Ciudad → Localidad), historial de puesto y de compensaciones.
- **Reclutamiento** (`/recruitment`) — requisiciones de personal, candidatos, postulaciones y entrevistas.
- **Contactos** (`/contacts`) — contactos de emergencia / referencias del empleado.
- **Datos maestros** (`/master-data`) — CRUD de catálogos: países, ciudades, localidades, áreas (`OrganizationUnit`) y puestos (`JobPosition`).
- **Administración** (`/admin`) — gestión de usuarios, roles y tenants.
- **Informes** (`/reports`) — dotación para la gerencia y organismos externos: activos a cualquier fecha (con filtros por sede, área y puesto), bajas de un período, dotación por área y sede con su evolución mensual, rotación (anual y mensual, voluntaria/involuntaria) y antigüedad por rangos. Gráficos SVG propios (`Components/Shared/Charts`) y exportación a Excel en cada pestaña. Los períodos de empleo contemplan reingresos (`Domain/Reports/EmploymentPeriods`). Licencias y vacaciones: ausentes en un período, saldo de vacaciones (días corridos; regla legal solo para Argentina, el resto "Sin regla cargada") y ausentismo mensual sin vacaciones, en días hábiles según los feriados del lugar de trabajo (`Data/Reports/LeaveReport`). Sueldos (además exigen "Ver compensaciones"): nómina a una fecha, masa salarial mensual, aumentos de un período y sueldos por puesto, en moneda local y USD, con subtotales por moneda local (no se suman ARS con UYU) (`Data/Reports/CompensationReport`). Reclutamiento y desempeño: búsquedas del período (días abiertas, vencidas), tiempo de contratación, postulaciones por etapa, fuentes y motivos de rechazo, distribución de calificaciones y evaluaciones pendientes (`Data/Reports/RecruitmentReport`). Permiso "Ver informes".
- **Licencias en Uruguay** (`Domain/Labor/UruguayLeave`): licencia anual de la Ley 12.590 (20 días más 1 al quinto año y otro cada 4; proporcional 1,66 por mes el primer año; se genera un año y se goza al siguiente; se cuenta sin domingos ni feriados) y licencias especiales (paternidad, matrimonio, duelo, estudio según las horas semanales del legajo, maternidad, adopción, donación de sangre, exámenes médicos, cuidado por discapacidad). Igual que la LCT, solo advierte. El legajo y el informe de saldo usan la ley del país de cada empleado (`ILeaveLaw`, `LeaveLaws.For`).
- **Moneda de los sueldos**: ARS, USD o UYU. La moneda local del empleado sale del país cuya ley lo rige (Uruguay → UYU, resto → ARS); el tipo de cambio es moneda local por dólar y se guardan el monto local y el equivalente en USD (`Domain/Employees/Currency`, `SalaryAmounts`).
- **Auditoría** (`/audit`) — quién cambió qué y cuándo, con valores anteriores y nuevos, para un auditor externo (permiso "Ver auditoría": rol Auditor y administradores; el Analista RRHH no lo tiene). Filtros por período, operador, legajo, tipo de dato y acción; exportación a Excel, que también queda registrada. Se registra sola en cada `SaveChanges` (`Data/Auditing/AuditInterceptor`); la tabla `AuditEntries` no admite UPDATE ni DELETE (disparador `TR_AuditEntries_Immutable`).

## Multi-tenant

Todas las entidades de negocio implementan `ITenantScoped` (propiedad `TenantId`). Las consultas a datos maestros y de empleados se filtran siempre por tenant; al resolver "el tenant actual" en ausencia de autenticación multi-tenant completa, se usa el primer tenant creado (`Tenants.OrderBy(t => t.CreatedAt).First()`) para garantizar un resultado determinístico.

## Requisitos previos

- [.NET SDK 10.0.300+](https://dotnet.microsoft.com/download) (ver [global.json](global.json))
- SQL Server LocalDB (incluido con Visual Studio) o una instancia de SQL Server accesible
- (Opcional) Credenciales OAuth de Microsoft/Google si se quiere habilitar login externo

## Configuración inicial

1. Cloná el repositorio y restaurá los paquetes:
   ```bash
   dotnet restore
   ```
2. Verificá la cadena de conexión en [src/HumanFlow.Web/appsettings.json](src/HumanFlow.Web/appsettings.json) (por defecto apunta a `localhost\HumanFlow` con autenticación de Windows).
3. **Nunca** completes `ClientId`/`ClientSecret` en `appsettings.json` ni los commitees. Configurá credenciales de login externo (si las necesitás) vía `dotnet user-secrets`:
   ```bash
   dotnet user-secrets set "Authentication:Microsoft:ClientId" "..." --project src/HumanFlow.Web
   dotnet user-secrets set "Authentication:Microsoft:ClientSecret" "..." --project src/HumanFlow.Web
   ```
4. Ejecutá la aplicación:
   ```bash
   dotnet run --project src/HumanFlow.Web/HumanFlow.Web.csproj --launch-profile https
   ```

La base de datos, las migraciones pendientes y los datos demo (tenant, países/ciudades/localidades, empleados de ejemplo) se crean/aplican automáticamente al iniciar (`StartupInitializer`), no se requiere correr `dotnet ef database update` manualmente en desarrollo.

## Tests

```bash
dotnet test
```

Las pruebas de integración crean una base descartable (`HumanFlow_IT_<guid>`) en LocalDB, le aplican todas las migraciones y la borran al terminar. Para usar otro servidor, definí la variable `HUMANFLOW_TEST_SQL` con una cadena de conexión (sin base: la crea la prueba). Verifican, entre otras cosas, que toda tabla con `TenantId` esté cubierta por la política de Row-Level Security: al agregar una tabla por tenant, sumala a `rls.TenantIsolation` en su migración.

Las pruebas de pantallas (bUnit) renderizan cada componente con una base en memoria y un usuario real cuyos permisos salen de la base (rol → permisos), igual que en la app. Base común: `ComponentTestBase` (`SignInWith(país, permisos...)`, `Revoke(permiso)`, `NewDb()`).

## Convenciones técnicas

- **Soft delete**: las entidades se marcan con `IsDeleted = true` + `UpdatedAt`; nunca se usa `DbContext.Remove()` en código de aplicación.
- **Resolución de tenant**: siempre ordenada por `CreatedAt` para evitar resultados no determinísticos cuando existe más de un tenant.
- **Selects en cascada** (`Country` → `City` → `Locality`): se deshabilitan con `disabled="@(!Guid.TryParse(...))"` hasta que el padre tenga un valor válido, y se resetean los hijos con `@bind:after`.
- **Secretos**: credenciales (OAuth, connection strings sensibles) solo vía `dotnet user-secrets`, jamás en código o `appsettings.json`.
