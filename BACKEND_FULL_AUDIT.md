# Auditoría técnica completa del backend MDEPS / Vantage PMO

**Fecha de auditoría:** 2026-11-29  
**Repositorio revisado:** `MDEPS-Backend` (solución `vantagePMO-platform.sln`)  
**Proyecto ejecutable:** `vantagePMO-platform/vantagePMO-platform.csproj`  
**Commit observado:** `062e857` (`main`)  
**Stack:** ASP.NET Core / .NET 10, EF Core 10, `MySql.EntityFrameworkCore`, MySQL, JWT propio  
**Alcance:** revisión estática del código real y compilación local; no se modificó código fuente ni se probó contra una instancia MySQL/Railway real.

## 0. Resumen ejecutivo

El backend **compila** y la mayor parte de sus módulos consulta o persiste mediante EF Core/MySQL. Se identificaron **66 acciones HTTP**, **33 entidades EF** en el snapshot y ninguna implementación que lance `NotImplementedException`. Sin embargo, no debe considerarse listo para producción ni seguro para una app móvil sin ajustes previos.

Hallazgos prioritarios:

| Severidad | Hallazgo | Impacto |
|---|---|---|
| **Crítica** | Casi todos los controladores tienen `[AllowAnonymous]`, incluidos Projects, Tasks, Risks, Meetings, Support y administración. | Lectura y mutación de datos sin autenticación. |
| **Crítica** | El secreto JWT por defecto es literal y conocido: `Place here your secret for token generation`. Producción repite el mismo valor. | Si no se sobrescribe con `TokenSettings__Secret`, cualquiera que conozca el repositorio puede firmar tokens válidos. |
| **Crítica** | `appsettings.Production.json` usa `%DATABASE_URL%`, `%DATABASE_USER%`, etc. .NET no expande esa sintaxis. | Railway intentará conectar literalmente al host `%DATABASE_URL%` salvo que se defina `ConnectionStrings__DefaultConnection`. |
| **Alta** | No se usa `AddAuthentication().AddJwtBearer()`. La autenticación es middleware propio y no exige el esquema `Bearer`. | Integración no estándar, Swagger sin security scheme, controles incompletos y mayor riesgo de bypass/error. |
| **Alta** | No hay autorización por rol, ownership o permisos. | Cualquier token válido puede acceder a cualquier perfil protegido; los demás recursos ni siquiera requieren token. |
| **Alta** | No existe ninguna FK en las migraciones. `UserId`, `BoardId` y nombres de proyecto son escalares sin relaciones EF. | Se pueden crear proyectos/tareas huérfanos; borrar o cambiar referencias no conserva integridad. |
| **Alta** | CORS permite cualquier origen, header y método. | Superficie excesiva para producción; cualquier web puede llamar a la API. |
| **Alta** | El endpoint legacy `GET /users` admite `username`/`password` en query string y devuelve éxito vacío cuando las credenciales fallan. | Contraseñas expuestas en logs, historial, proxies y telemetría; contrato de autenticación ambiguo. |
| **Alta** | `Database.Migrate()` se ejecuta al iniciar y dos seeders corren también en producción. | Arranque puede fallar por permisos/conectividad o carreras entre réplicas; producción recibe datos de muestra. |
| **Media** | Risks, Risk Matrix y Compliance son solo lectura; Milestones no tiene controlador propio y vive como JSON en Project. | No existe CRUD móvil independiente para riesgos o hitos. |
| **Media** | Validación de DTOs es escasa; no hay DataAnnotations/FluentValidation en los DTOs auditados. | Muchos errores de longitud/rango llegan a BD y terminan en 500. |
| **Media** | `PATCH /profiles/{id}` con fecha inválida lanza `ArgumentException` antes del servicio y el middleware la convierte en 500. | Un error del cliente se reporta como falla interna. |
| **Media** | `GET /api/v1/tasks` devuelve dos esquemas diferentes según query string. | Un cliente Android/Flutter no puede modelar una respuesta estable sin lógica especial. |
| **Media** | `Microsoft.OpenApi 2.4.1` reporta `NU1903` (vulnerabilidad alta) durante `dotnet build --no-restore`. | Dependencia vulnerable en el grafo actual. |

**Conclusión:** IAM básico, Profiles, Projects y CollaborationTasks tienen una base funcional real, pero requieren hardening de seguridad, configuración Railway e integridad referencial antes de producción. Risks y Milestones no cumplen un CRUD independiente.

---

## 1. Inventario real de endpoints y seguridad

### 1.1 Cómo se interpreta la seguridad en este proyecto

El proyecto define atributos propios, no los de `Microsoft.AspNetCore.Authorization`:

- `[AllowAnonymous]`: hace que `RequestAuthorizationMiddleware` omita toda validación.
- `[Authorize]`: es un filtro propio que comprueba `HttpContext.Items["User"]`.
- **Protegido por defecto**: aunque un controlador no tenga `[Authorize]`, el middleware exige token a todo endpoint que no tenga `[AllowAnonymous]`. Esto afecta a `ProfilesController`.
- Un `[AllowAnonymous]` en una acción prevalece sobre el `[Authorize]` de clase.

Por tanto, en las tablas siguientes:

- **Anónimo** = existe `[AllowAnonymous]` efectivo.
- **Protegido por defecto** = no existe `[AllowAnonymous]`; el middleware propio exige token, aunque falte `[Authorize]`.

### 1.2 IAM

| Verbo | Ruta exacta | Acción | Seguridad |
|---|---|---|---|
| POST | `/api/v1/authentication/sign-in` | Sign in | Anónimo (override de `[Authorize]`) |
| POST | `/api/v1/authentication/sign-up` | Sign up y crear perfil | Anónimo (override de `[Authorize]`) |
| GET | `/api/v1/users/{id:int}` | Perfil por user id | Anónimo |
| GET | `/api/v1/users` | Lista usuarios, lookup por `email` o sign-in legacy por `username`/`password` | Anónimo |
| POST | `/api/v1/users` | Registro alternativo para frontend | Anónimo |
| PATCH | `/api/v1/users/{id:int}` | Actualización de perfil/password | Anónimo |

**Observación crítica:** aunque `AuthenticationController` y `UsersController` llevan `[Authorize]`, **todas sus acciones actuales llevan `[AllowAnonymous]`**. En la práctica no existe una acción IAM protegida.

`GET /api/v1/users` es especialmente problemático: acepta `email`, `username` y `password` por query string. En el flujo legacy de sign-in devuelve un array con `id`, `username` y `email`, pero **no devuelve JWT**; ante credenciales inválidas devuelve `200 []`. Los clientes nuevos deben usar exclusivamente `POST /api/v1/authentication/sign-in` y este flujo legacy debe retirarse.

### 1.3 Profiles

| Verbo | Ruta exacta | Acción | Seguridad |
|---|---|---|---|
| GET | `/api/v1/profiles/{id:int}` | Perfil por id de perfil | **Protegido por defecto** |
| GET | `/api/v1/profiles?email={email}` | Perfil por email | **Protegido por defecto** |
| PATCH | `/api/v1/profiles/{id:int}` | Actualización parcial | **Protegido por defecto** |
| GET | `/api/v1/stats?userId={int?}` | Estadísticas calculadas | Anónimo |
| GET | `/api/v1/profile-skills?userId={int?}` | Skills por usuario | Anónimo |
| GET | `/api/v1/endorsements?userId={int?}` | Endorsements por usuario | Anónimo |

No existe `POST /profiles`; el perfil se crea como parte de sign-up o del flujo alternativo de Users.

### 1.4 Projects y Milestones

| Verbo | Ruta exacta | Acción | Seguridad |
|---|---|---|---|
| GET | `/api/v1/projects` | Listar proyectos | Anónimo |
| GET | `/api/v1/projects/{id:int}` | Proyecto por id | Anónimo |
| POST | `/api/v1/projects` | Crear proyecto | Anónimo |
| PUT | `/api/v1/projects/{id:int}` | Reemplazar datos de proyecto | Anónimo |

No hay rutas `/milestones`. Los hitos se crean/leen/reemplazan dentro del array `milestones` de Project.

### 1.5 Collaboration Tasks / Boards

| Verbo | Ruta exacta | Acción | Seguridad |
|---|---|---|---|
| GET | `/api/v1/boards` | Listar tableros | Anónimo |
| GET | `/api/v1/board-members?boardId={int}` | Miembros por tablero | Anónimo |
| GET | `/api/v1/tasks` | Por defecto devuelve DashboardTask | Anónimo |
| GET | `/api/v1/tasks?scope=collaboration` | Devuelve CollaborationTask | Anónimo |
| GET | `/api/v1/tasks?boardId={int}` | CollaborationTask filtradas por tablero | Anónimo |
| POST | `/api/v1/tasks` | Crear CollaborationTask | Anónimo |
| PUT | `/api/v1/tasks/{id:int}` | Actualizar CollaborationTask | Anónimo |
| DELETE | `/api/v1/tasks/{id:int}` | Eliminar CollaborationTask | Anónimo |

Las tres variantes GET corresponden a **una sola acción HTTP**; se muestran separadas porque cambian materialmente el contrato de respuesta.

### 1.6 Governance / Risk & Compliance

| Verbo | Ruta exacta | Acción | Seguridad |
|---|---|---|---|
| GET | `/api/v1/risks` | Listar riesgos | Anónimo |
| GET | `/api/v1/risk-matrix` | Listar matrices de riesgo | Anónimo |
| GET | `/api/v1/compliance-metrics` | Listar métricas de cumplimiento | Anónimo |

No existen POST, PUT, PATCH, DELETE ni GET por id para estos recursos.

### 1.7 Analytics, Dashboard, Reports y Resource Planning

| Contexto | Verbo | Ruta exacta | Seguridad |
|---|---|---|---|
| Analytics | GET | `/api/v1/analytics` | Anónimo |
| Dashboard | GET | `/api/v1/departments` | Anónimo |
| Dashboard | GET | `/api/v1/schedule` | Anónimo |
| Dashboard | GET | `/api/v1/tasks` sin `boardId`/scope collaboration | Anónimo |
| Reports | GET | `/api/v1/reports` | Anónimo |
| Resource Planning | GET | `/api/v1/resource-planning` | Anónimo |

### 1.8 Meetings

| Verbo | Ruta exacta | Seguridad |
|---|---|---|
| GET | `/api/v1/meetings` | Anónimo |
| GET | `/api/v1/meetings/{id:int}` | Anónimo |
| POST | `/api/v1/meetings` | Anónimo |
| POST | `/api/v1/meetings/{meetingId:int}/agreements/{agreementId:int}/convert-to-task` | Anónimo |
| GET | `/api/v1/meetings/{id:int}/minutes/export` | Anónimo |

### 1.9 ChatHub

| Verbo | Ruta exacta | Parámetros | Seguridad |
|---|---|---|---|
| GET | `/api/v1/chat-users` | — | Anónimo |
| GET | `/api/v1/chats` | — | Anónimo |
| POST | `/api/v1/chats` | body | Anónimo |
| PATCH | `/api/v1/chats/{id}` | body | Anónimo |
| GET | `/api/v1/chat-messages` | query definida por controlador | Anónimo |
| POST | `/api/v1/chat-messages` | body | Anónimo |
| GET | `/api/v1/chat-pinned-assets?chatId={string}` | `chatId` | Anónimo |
| GET | `/api/v1/chat-insights?chatId={string}` | `chatId` | Anónimo |

### 1.10 Schedule (agenda de usuario)

| Verbo | Ruta exacta | Seguridad |
|---|---|---|
| POST | `/api/v1/user-schedules` | Anónimo |
| GET | `/api/v1/user-schedules/{id}` | Anónimo |
| GET | `/api/v1/user-schedules/user/{userId}` | Anónimo |
| GET | `/api/v1/user-schedules/user/{userId}/range?startDate={DateTime}&endDate={DateTime}` | Anónimo |
| PUT | `/api/v1/user-schedules/{id}` | Anónimo |
| DELETE | `/api/v1/user-schedules/{id}` | Anónimo |

### 1.11 Support, Settings, Workspace y System Administration

| Contexto | Verbo | Ruta exacta | Seguridad |
|---|---|---|---|
| Support | GET | `/api/v1/support-tickets` | Anónimo |
| Support | POST | `/api/v1/support-tickets` | Anónimo |
| Support | PUT | `/api/v1/support-tickets/{id:int}` | Anónimo |
| Settings | GET | `/api/v1/user-settings` | Anónimo |
| Settings | PUT | `/api/v1/user-settings` | Anónimo |
| Workspace | GET | `/api/v1/workspace-selection?userId={int}` | Anónimo |
| Workspace | POST | `/api/v1/workspace-selection` | Anónimo |
| System Administration | GET | `/api/v1/branding` | Anónimo |
| System Administration | PUT | `/api/v1/branding` | Anónimo |
| System Administration | GET | `/api/v1/subscription` | Anónimo |
| System Administration | PUT | `/api/v1/subscription` | Anónimo |
| System Administration | GET | `/api/v1/subscription/{id:int}/renew` | Anónimo |
| System Administration | GET | `/api/v1/admin-policy` | Anónimo |
| System Administration | PUT | `/api/v1/admin-policy` | Anónimo |
| System Administration | GET | `/api/v1/system-settings` | Anónimo |
| System Administration | PUT | `/api/v1/system-settings` | Anónimo |
| System Administration | GET | `/api/v1/login-attempts` | Anónimo |

> `GET /subscription/{id}/renew` cambia estado mediante GET. Esto viola semántica HTTP, facilita ejecuciones accidentales por caché/prefetch y debe cambiarse a POST/PATCH.

### 1.12 Configuración JWT real

`Program.cs` solo hace:

```csharp
builder.Services.Configure<TokenSettings>(builder.Configuration.GetSection("TokenSettings"));
app.UseRequestAuthorization();
app.UseAuthorization();
```

No existe una llamada a `AddAuthentication`, `AddJwtBearer` ni una configuración de esquemas/policies. El paquete JwtBearer está referenciado, pero no se usa.

`TokenService` genera un JWT:

- firmado con HMAC-SHA256 y `TokenSettings.Secret`;
- vida de 7 días;
- claim `ClaimTypes.Sid`: id entero del usuario;
- claim `ClaimTypes.Name`: username;
- sin issuer;
- sin audience;
- sin role/scope/permission.

Al validar:

- valida la firma;
- no valida issuer ni audience;
- usa `ClockSkew = TimeSpan.Zero`;
- extrae **solo `Sid`** para cargar al usuario desde MySQL;
- no construye `HttpContext.User/ClaimsPrincipal`; guarda la entidad en `HttpContext.Items["User"]`;
- no comprueba roles porque el token no contiene roles y no hay policies.

El header no exige literalmente `Bearer`. El código toma `Authorization`, hace `Split(' ').Last()` y valida el último fragmento. Funcionan tanto `Bearer <jwt>` como `Foo <jwt>` e incluso `Authorization: <jwt>`. Para clientes móviles conviene enviar el formato estándar `Authorization: Bearer <jwt>`, pero el backend actual no lo fuerza.

---

## 2. Persistencia real en MySQL / EF Core

### 2.1 Conexión y ciclo de vida

- `AppDbContext` usa `options.UseMySQL(connectionString)`.
- La cadena se toma de `ConnectionStrings:DefaultConnection`.
- `UnitOfWork.CompleteAsync()` ejecuta `SaveChangesAsync`.
- `BaseRepository<T>` usa `DbContext.Set<T>()` para add/find/update/delete/list.
- Se aplican migraciones automáticamente en cada arranque mediante `context.Database.Migrate()`.
- En Development se ejecutan seeders para Projects, Dashboard, ChatHub, Reports, Analytics, Meetings, Support, Settings, SystemAdministration y TaskCollaboration.
- **En todos los ambientes**, incluidos Production, se ejecutan `RiskComplianceSampleDataSeeder` y `ResourcePlanningSampleDataSeeder`.

### 2.2 Entidades/tablas reales del snapshot

El snapshot vigente contiene 33 entidades:

| Bounded Context | Entidad EF | Tabla final |
|---|---|---|
| IAM | User | `users` |
| Profiles | Profile | `profiles` |
| Profiles | ProfileStats | `profile_stats` |
| Profiles | ProfileSkill | `profile_skills` |
| Profiles | Endorsement | `endorsements` |
| Projects | Project | `projects` |
| Dashboard | DashboardTask | `dashboard_tasks` |
| Dashboard | Department | `departments` |
| Dashboard | ScheduleItem | `schedules` |
| ChatHub | ChatUser | `chat_users` |
| ChatHub | Chat | `chats` |
| ChatHub | ChatMessage | `chat_messages` |
| ChatHub | ChatPinnedAsset | `chat_pinned_assets` |
| ChatHub | ChatInsight | `chat_insights` |
| Reports | Report | `reports` |
| Analytics | AnalyticsDashboard | `analytics` |
| Meetings | Meeting | `meetings` |
| Support | SupportTicket | `support_tickets` |
| Settings | UserSettings | `user_settings` |
| SystemAdministration | Branding | `brandings` |
| SystemAdministration | Subscription | `subscriptions` |
| SystemAdministration | AdminPolicy | `admin_policies` |
| SystemAdministration | SystemSettings | `system_settings` |
| SystemAdministration | LoginAttempt | `login_attempts` |
| TaskCollaboration | Board | `boards` |
| TaskCollaboration | BoardMember | `board_members` |
| TaskCollaboration | CollaborationTask | `collaboration_tasks` |
| Workspace | WorkspaceSelection | `workspace_selections` |
| Schedule | ScheduleEntry | `user_schedule_entries` |
| RiskCompliance | RiskItem | `risks` |
| RiskCompliance | RiskMatrix | `risk_matrices` |
| RiskCompliance | ComplianceMetrics | `compliance_metrics` |
| ResourcePlanning | ResourcePlanningDashboard | `resource_plannings` |

La convención global pluraliza y convierte a snake_case. Por eso configuraciones explícitas como `risk_matrix` y `branding` terminan en `risk_matrices` y `brandings` en el snapshot/migraciones.

### 2.3 Persistencia por módulo auditado

| Módulo | Lectura | Escritura | Evaluación real |
|---|---|---|---|
| Profiles | Repositorios EF por id/email/user id; skills/endorsements desde MySQL | PATCH llama `Update` + `SaveChangesAsync` | Real. La creación se hace durante sign-up; `ProfileCommandService.CreateProfile` solo agrega al change tracker y el UoW superior guarda después. |
| Profile Stats | Calcula al vuelo desde `projects`, no usa `profile_stats` | Sin endpoint | La tabla existe, pero el endpoint no la lee: deriva estadísticas desde Projects. |
| Projects | `ProjectRepository` consulta MySQL y ordena por id | POST/PUT hacen `SaveChangesAsync` | Real y funcional. |
| CollaborationTasks | Repositorios EF para boards/members/tasks | POST/PUT/DELETE hacen `SaveChangesAsync` | Real y funcional, sin validación relacional. |
| Risks | Repositorios EF listan `risks`, `risk_matrices`, `compliance_metrics` | Sin command service/endpoints de escritura; seeder inserta si vacío | Lectura real; CRUD de negocio incompleto. |
| Milestones | Se deserializan desde la columna JSON de Project | Se reemplazan con POST/PUT de Project | No son entidad/tabla/recurso independiente. |
| Analytics/Reports/Dashboard/ResourcePlanning | Repositorios EF de lectura | Seeders; sin CRUD público general | Lectura real, principalmente datos precargados. |
| ChatHub/Meetings/Support/Settings/SystemAdministration/Schedule/Workspace | Repositorios EF | Los endpoints de comando presentes guardan con UoW | Implementaciones reales; no se hallaron stubs explícitos. |

Los `return null` encontrados en command services representan validación/no encontrado, no stubs. No se encontró `NotImplementedException`, `TODO` funcional ni repositorio en memoria.

### 2.4 Relaciones y llaves foráneas

**Resultado determinante: no hay ninguna FK generada en las migraciones.** La búsqueda de `ForeignKey`, `AddForeignKey`, `principalTable` y `table.ForeignKey` no devuelve resultados.

| Campo conceptual | Columna requerida en C# / BD | FK real | Consecuencia |
|---|---:|---:|---|
| `Profile.UserId` | Sí; índice único | No | Sign-up normalmente crea User primero, pero BD permite un profile con user inexistente. |
| `ProfileStats.UserId` | Sí; índice único | No | Puede quedar huérfano; además el endpoint no usa esta tabla. |
| `ProfileSkill.UserId` | Sí; índice no único | No | Skills huérfanos posibles. |
| `Endorsement.UserId` | Sí; índice no único | No | Endorsements huérfanos posibles. |
| `Project.UserId` | `int`, por defecto 0 | No | Crear proyecto **no exige** Profile/User existente; `userId` omitido se guarda como 0. |
| `CollaborationTask.BoardId` | `int` | No | Crear/actualizar tarea **no exige** Board existente. |
| `BoardMember.BoardId` | `int` | No | Miembro huérfano posible. |
| `CollaborationTask.Project` | `string` | No | Es un nombre/texto, no `ProjectId`; no referencia Projects. |
| `WorkspaceSelection.UserId` | Sí; índice único | No | Selección para usuario inexistente posible. |
| `ScheduleEntry.UserId` | Sí; índice | No | Agenda huérfana posible. |

TeamMembers y Milestones son listas serializadas como JSON en la fila de Project. No hay tablas, FKs ni consultas individuales para ellos.

### 2.5 Riesgos operacionales de EF

1. `Database.Migrate()` hace que la disponibilidad de la API dependa de conectividad, permisos DDL y migraciones en cada arranque.
2. Dos réplicas Railway pueden competir aplicando migraciones/seeders.
3. Los seeders de RiskCompliance y ResourcePlanning corren en Production; aunque comprueban si hay filas, introducen datos de muestra automáticamente.
4. La configuración global cambia nombres de tabla después de `ToTable`; debe evitarse asumir el nombre literal configurado antes de verificar el snapshot.
5. El modelo depende de columnas JSON/text para varios value objects y colecciones; MySQL no puede imponer integridad interna sobre esos arrays.

---

## 3. Contratos JSON exactos y validaciones

### 3.1 Convenciones generales

- ASP.NET Core usa los defaults web de `System.Text.Json`: propiedades JSON en **camelCase**.
- Los records no tienen `[JsonPropertyName]`; los nombres siguientes derivan directamente de sus parámetros.
- Los DTOs auditados no tienen `[Required]`, `[Range]`, `[MaxLength]` ni FluentValidation.
- Por `[ApiController]`, JSON mal formado, body ausente o un campo no-nullable imposible de enlazar puede producir 400 automático (`ValidationProblemDetails`).
- Errores no controlados pasan por `GlobalExceptionHandlerMiddleware`, que responde 500 con Problem Details genérico.
- Para Profiles/Projects, errores de dominio usan `ProblemDetailsFactory`; pueden ser 400/404/409/500.
- Los ejemplos muestran la forma completa. En PATCH los campos nullable pueden omitirse.

### 3.2 Profiles

#### GET `/api/v1/profiles/{id:int}`

Entrada: path `id` entero. Requiere token por defecto.

200:

```json
{
  "id": 12,
  "name": "Ada Lovelace",
  "dateOfBirth": "10/12/1990",
  "role": "Project Manager",
  "email": "ada@example.com",
  "department": "PMO",
  "joined": "November 2026",
  "avatarSeed": "Ada",
  "availability": "AVAILABLE FOR CONSULT",
  "experience": "8 years",
  "deliveryRate": "96%",
  "activeBudget": "$2M",
  "bio": ["Text"],
  "certifications": ["PMP"],
  "skillsDescription": "Portfolio delivery",
  "location": "Lima",
  "yearsActive": "8",
  "availabilityLabel": "Accepting New Leads"
}
```

Tipos: `id` int; `dateOfBirth` string `dd/MM/yyyy` o null; `bio`/`certifications` arrays de string; el resto string. Nota: el `id` expuesto aquí es `Profile.Id`, no `User.Id`.

- 404: perfil inexistente (incluye ids <= 0 que pasan el constraint `int`).
- 401: header/token ausente o inválido.
- 500: error MySQL u otra excepción.

#### GET `/api/v1/profiles?email={email}`

- 200: mismo `ProfileResource`.
- 400: email ausente/vacío.
- 404: no existe **o el formato de email es inválido**; `ProfileQueryService` captura `ArgumentException` y devuelve null.
- 401/500: como arriba.

#### PATCH `/api/v1/profiles/{id:int}`

Todos los campos son opcionales/nullable; `null` significa “no cambiar”:

```json
{
  "name": "Ada Byron",
  "email": "ada.byron@example.com",
  "role": "Program Manager",
  "dateOfBirth": "10/12/1990",
  "department": "PMO",
  "joined": "November 2026",
  "avatarSeed": "Ada",
  "availability": "AVAILABLE",
  "experience": "8 years",
  "deliveryRate": "96%",
  "activeBudget": "$2M",
  "bio": ["Text 1", "Text 2"],
  "certifications": ["PMP"],
  "skillsDescription": "Portfolio delivery",
  "location": "Lima",
  "yearsActive": "8",
  "availabilityLabel": "Accepting New Leads"
}
```

200: `ProfileResource` completo.

Validaciones efectivas:

- `name`: no whitespace, máximo 120; si falla, 400.
- `email`: no whitespace, máximo 160, regex de email; si falla dentro del servicio, 400.
- email duplicado: 409.
- `dateOfBirth`: exactamente `dd/MM/yyyy`. **Bug:** formato inválido lanza antes del servicio y responde 500, no 400.
- Otros máximos EF: role/department/avatar/availability/yearsActive/availabilityLabel 120; joined/experience/deliveryRate/activeBudget 60; skillsDescription 1000; location 160. No se validan en API: un exceso suele terminar en DbUpdateException → 500.
- `{}` es válido y devuelve 200 sin cambios si el perfil existe.
- 404: id inexistente.
- 401: token ausente/inválido.

#### GET `/api/v1/stats?userId={int?}`

200 siempre devuelve array:

```json
[
  {
    "id": 0,
    "userId": 5,
    "totalProjects": 3,
    "onTrack": 2,
    "atRisk": 1,
    "trend": 67,
    "portfolioHealth": "Healthy",
    "attentionItems": 1
  }
]
```

- Si `userId > 0`, calcula un objeto desde Projects y lo envuelve en array.
- Si falta, es 0 o negativo, devuelve estadísticas de todos los userId presentes en Projects.
- No da 404 por usuario inexistente; puede devolver estadística vacía/calculada.

#### GET `/api/v1/profile-skills?userId={int?}`

```json
[
  { "id": 1, "userId": 5, "name": "Risk Management", "percentage": 90 }
]
```

Si falta o `userId <= 0`, devuelve `[]` con 200. No hay 404.

#### GET `/api/v1/endorsements?userId={int?}`

```json
[
  {
    "id": 1,
    "userId": 5,
    "quote": "Excellent delivery.",
    "authorName": "Grace Hopper",
    "authorRole": "CTO",
    "authorAvatarSeed": "Grace"
  }
]
```

Si falta o `userId <= 0`, devuelve `[]` con 200. No hay 404.

### 3.3 Projects y Milestones

#### POST `/api/v1/projects`

Request completo:

```json
{
  "name": "ERP Migration",
  "category": "Technology",
  "description": "Migrate core ERP",
  "progress": 25,
  "status": "healthy",
  "startDate": "2026-11-01",
  "endDate": "2027-05-01",
  "dueDate": "May 1, 2027",
  "manager": "Ada Lovelace",
  "userId": 5,
  "teamMembers": [
    { "id": 10, "name": "Grace Hopper", "avatar": "GH" }
  ],
  "milestones": [
    { "id": 1001, "name": "Discovery", "date": "2026-12-15", "type": "pending" }
  ]
}
```

Tipos: `name` string no-null; `progress` int nullable; `userId` int nullable; ids internos de members/milestones son `long`; `teamMembers`/`milestones` arrays nullable; fechas son strings sin parsing.

Defaults efectivos al crear:

| Campo omitido/null | Valor persistido |
|---|---|
| `progress` | `0` |
| `userId` | `0` |
| `status` | `"healthy"` |
| `category`, `description`, fechas, `manager` | `""` |
| `teamMembers`, `milestones` | `[]` |
| `milestone.type` omitido | Normalmente 400 por binding no-nullable; el default de la clase de dominio solo aplica si se construye sin assembler. |

201 response:

```json
{
  "id": 42,
  "name": "ERP Migration",
  "category": "Technology",
  "description": "Migrate core ERP",
  "progress": 25,
  "status": "healthy",
  "startDate": "2026-11-01",
  "endDate": "2027-05-01",
  "dueDate": "May 1, 2027",
  "manager": "Ada Lovelace",
  "userId": 5,
  "teamMembers": [{ "id": 10, "name": "Grace Hopper", "avatar": "GH" }],
  "milestones": [{ "id": 1001, "name": "Discovery", "date": "2026-12-15", "type": "pending" }]
}
```

Validaciones/status:

- 400: `name` null/ausente por model binding o whitespace por command service; JSON/tipos inválidos.
- **No valida** progress 0–100, userId positivo/existente, status permitido, fechas, ids/nombres de members/milestones.
- Longitudes EF: name 200, category 120, description 2000, status 60, start/end 40, due 80, manager 120. Exceso llega a BD y el servicio devuelve 500.
- 500: DbUpdateException u otra excepción.
- No hay 404 en create.

#### GET `/api/v1/projects` y GET `/api/v1/projects/{id:int}`

- Lista: 200 con array de `ProjectResource`, ordenado por id; vacío = `[]`.
- Por id: 200 con objeto; 404 Problem Details si no existe; 500 ante error de persistencia.
- Ambos son anónimos.

#### PUT `/api/v1/projects/{id:int}`

Usa el mismo esquema que create, pero `userId` nullable conserva el anterior si es null. Los demás efectos son de reemplazo:

- `progress` null → `0`.
- category/description/start/end/due/manager null → `""`.
- teamMembers/milestones null → `[]`.
- status null → conserva status anterior.

Status: 200 con Project completo; 400 por name inválido; 404 si id no existe; 500 por BD/inesperado. No hay validación de FK ni rangos.

#### Milestones

Contrato exacto embebido:

```json
{ "id": 1001, "name": "Discovery", "date": "2026-12-15", "type": "pending" }
```

`id`: long; `name`: string; `date`: string nullable; `type`: string. No se validan unicidad, formato de fecha, tipo permitido o nombre. No existen 404/CRUD individuales; para cambiar un milestone se envía el array completo en PUT Project.

### 3.4 Collaboration Tasks

#### POST `/api/v1/tasks`

```json
{
  "boardId": 1,
  "project": "ERP Migration",
  "title": "Define cutover plan",
  "description": "Draft and review",
  "assignee": "Ada Lovelace",
  "assigneeAvatar": "AL",
  "assigneeColor": "#2563eb",
  "status": "in-progress",
  "priority": "high",
  "priorityColor": "#dc2626",
  "completed": false,
  "comments": 0,
  "attachments": 0,
  "dueDate": "2026-12-15",
  "progress": 20,
  "department": "PMO"
}
```

No-nullable: `boardId` int, `title` string, `status` string, `priority` string, `completed` bool, `comments` int, `attachments` int, `progress` int. Los demás son nullable.

Defaults de dominio para nullable: strings generales `""`; `assigneeColor` y `priorityColor` → `"#6b7280"`.

201 response:

```json
{
  "id": 77,
  "boardId": 1,
  "project": "ERP Migration",
  "title": "Define cutover plan",
  "description": "Draft and review",
  "assignee": "Ada Lovelace",
  "assigneeAvatar": "AL",
  "assigneeColor": "#2563eb",
  "status": "in-progress",
  "priority": "high",
  "priorityColor": "#dc2626",
  "completed": false,
  "comments": 0,
  "attachments": 0,
  "dueDate": "2026-12-15",
  "progress": 20,
  "department": "PMO"
}
```

Validación/status:

- 400 automático por JSON/tipos/campos no-nullable ausentes; 400 explícito si title es whitespace.
- No valida Board existente, Project existente, rangos de progress/comments/attachments ni enums de status/priority.
- Longitudes EF: project 120, title 300, description 2000, assignee 120, avatars 10, colores 20, status/priority 40, dueDate 20, department 120. Excesos o errores MySQL no se capturan en el command service y terminan en 500 global.

#### PUT `/api/v1/tasks/{id:int}`

Mismo body y response que POST. Reemplaza todos los campos.

- 200: actualizado.
- 404: id inexistente.
- **Bug:** title whitespace hace que el servicio devuelva null y el controlador responde 404, aunque el recurso exista; debería ser 400.
- 500: fallo EF/MySQL.

#### DELETE `/api/v1/tasks/{id:int}`

- 204: eliminado.
- 404: inexistente.
- 500: fallo EF/MySQL.

#### GET `/api/v1/tasks`

Sin query o con un scope distinto de `collaboration`, devuelve **DashboardTaskResource**, no CollaborationTaskResource. Con `scope=collaboration` o cualquier `boardId` presente devuelve el array del contrato anterior.

Esto es un contrato discriminado por query sin envoltorio/tipo indicador y constituye un riesgo directo para Retrofit/Kotlin serialization, Dart `json_serializable` y clientes generados desde OpenAPI.

### 3.5 Risks / Risk Matrix / Compliance

Solo existen GET sin body.

#### GET `/api/v1/risks`

```json
[
  {
    "id": 1,
    "riskId": "RSK-001",
    "description": "Vendor delay",
    "severity": "High",
    "likelihood": "Likely",
    "impact": "High",
    "status": "Open",
    "auditTrail": "Created",
    "auditDate": "2026-11-29",
    "flaggedBy": "PMO",
    "daysOpen": 10,
    "hasActionPlan": true,
    "segment": "Technology",
    "controlLog": "Weekly review"
  }
]
```

200 con array, incluido `[]`; 500 por BD. No hay 400/404 en la acción.

#### GET `/api/v1/risk-matrix`

```json
[
  {
    "id": 1,
    "segment": "Technology",
    "environment": "Production",
    "heatmapCells": [
      { "impact": "High", "likelihood": "Likely", "value": 4, "level": "Critical" }
    ]
  }
]
```

200 con array; 500 por BD. `heatmapCells` se almacena como JSON.

#### GET `/api/v1/compliance-metrics`

```json
[
  {
    "id": 1,
    "integrityPulse": 94.5,
    "integrityDelta": 1.2,
    "docCompliance": 90,
    "slaCompliance": 95,
    "systemIntegrityAlerts": [
      {
        "id": "ALT-1",
        "code": "DOC-01",
        "title": "Missing document",
        "description": "Required artifact is missing",
        "severity": "High",
        "time": "2h ago",
        "status": "Open"
      }
    ]
  }
]
```

200 con array; 500 por BD. Alerts se almacena como JSON. No hay endpoints de mutación ni validaciones de request.

### 3.6 Forma de errores

Los errores controlados usan aproximadamente RFC 7807 (`status`, `title`, `detail`, `instance` y, según factory, código adicional). El middleware global:

- token ausente/inválido → 401 JSON Problem Details;
- cancelación no capturada → 409;
- cualquier otra excepción → 500 genérico, sin filtrar el stack trace al cliente.

No todos los controladores son consistentes: varios devuelven plain string en 400/404, otros `NotFound()` vacío y otros Problem Details.

---

## 4. Despliegue en Railway

### 4.1 Cadena MySQL

`Program.cs` exige al iniciar:

```text
ConnectionStrings:DefaultConnection
```

La forma fiable de configurarla en Railway es una variable de entorno completa:

```text
ConnectionStrings__DefaultConnection=server=<host>;port=<port>;user=<user>;password=<password>;database=<database>
```

El doble underscore se traduce a `:` por el configuration provider de .NET.

Problema actual de Production:

```json
"DefaultConnection": "server=%DATABASE_URL%;user=%DATABASE_USER%;password=%DATABASE_PASSWORD%;database=%DATABASE_SCHEMA%"
```

ASP.NET Core **no interpola `%...%` dentro de valores JSON**. Esos placeholders quedan literales. Además, `DATABASE_URL` en muchas plataformas puede ser una URI completa, no solo hostname, por lo que tampoco debería insertarse tras `server=` sin parseo.

Recomendación operativa inmediata: definir `ConnectionStrings__DefaultConnection` como secreto Railway y no depender de ese valor JSON. Incluir `port` si el servicio MySQL no usa 3306.

### 4.2 JWT secret

La clave exacta de configuración es:

```text
TokenSettings__Secret=<secreto-aleatorio-largo>
```

Railway/.NET sobrescribirá `TokenSettings:Secret`. Debe ser un secreto criptográficamente aleatorio, con rotación planificada. Si no se define, el backend usa el placeholder comprometido del repositorio tanto en base como en Production.

No hay validación de opciones al arranque (`ValidateOnStart`) ni longitud mínima. Una clave vacía/corta puede causar fallos o seguridad insuficiente.

### 4.3 CORS

Configuración actual:

```csharp
policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
```

Para Android/Flutter nativos, CORS no suele aplicar, pero sí para Flutter Web y cualquier panel web. En producción debe existir una policy por ambiente con orígenes web explícitos. La policy actual no usa cookies/credentials, pero expone todos los endpoints anónimos a cualquier origen.

### 4.4 Puerto, Docker y HTTPS

- Dockerfile expone 8080/8081 y la imagen ASP.NET moderna usa normalmente 8080 por defecto.
- `UseHttpsRedirection()` solo se ejecuta en Development; en Railway se asume terminación TLS en el proxy, lo cual es razonable.
- Debe confirmarse que Railway enrute al puerto real de escucha. Si se usa `$PORT`, configurar `ASPNETCORE_URLS=http://0.0.0.0:$PORT` o fijar el target port del servicio a 8080.
- El Dockerfile está dentro de `vantagePMO-platform`, pero sus `COPY ["vantagePMO-platform/..." ...]` asumen que el **build context es la raíz del repositorio**. Si Railway configura Root Directory=`vantagePMO-platform`, esos paths fallarán.

### 4.5 Migraciones y disponibilidad

El proceso intenta conectar y migrar antes de atender tráfico. Railway fallará el deployment si:

- la variable no existe o usa placeholders;
- MySQL aún no está disponible;
- el usuario carece de DDL;
- una migración falla;
- dos instancias migran a la vez.

Para producción madura, separar migración en release job o aplicar un mecanismo de lock/retry controlado. Los seeders de Risk/ResourcePlanning no deberían ejecutarse incondicionalmente en producción.

### 4.6 Swagger y exposición

`UseSwagger()` y `UseSwaggerUI()` se habilitan en todos los ambientes. No hay definición OpenAPI de bearer security ni protección de Swagger. Esto facilita descubrimiento completo de la API en producción.

### 4.7 Checklist Railway mínimo

- [ ] `ASPNETCORE_ENVIRONMENT=Production`.
- [ ] `ConnectionStrings__DefaultConnection` completo y probado.
- [ ] `TokenSettings__Secret` aleatorio y no reutilizado.
- [ ] Puerto/target port coherente con 8080 o `ASPNETCORE_URLS`.
- [ ] Build context en raíz del repositorio si se usa el Dockerfile actual.
- [ ] Usuario MySQL con permisos apropiados para la estrategia de migración.
- [ ] CORS restringido para Flutter Web/paneles.
- [ ] Desactivar/proteger Swagger en Production.
- [ ] Evitar seeders de muestra en Production.
- [ ] Health checks separados de endpoints que dependan de datos sembrados.

---

## 5. Matriz de viabilidad Android / Flutter

Escala solicitada:

- **A — Listo para consumir ya mismo:** contrato utilizable y operación respaldada por EF/MySQL.
- **B — Funcional con ajuste menor:** la base existe, pero hay un ajuste concreto antes de integración robusta/producción.
- **C — No implementado:** falta la operación principal esperada o solo existe mock/seeding/lectura parcial.

> La categoría A evalúa capacidad funcional de consumo, no certifica seguridad de producción. El hardening transversal sigue siendo obligatorio.

| Módulo | Estado | Evidencia / ajuste requerido |
|---|---|---|
| IAM Sign-in/Sign-up | **B** | Funciona contra MySQL y emite JWT. Ajustar a `AddJwtBearer`, validar esquema Bearer/issuer/audience, secreto seguro y cerrar Users anónimos. |
| Profiles: get/update | **B** | Lee/persiste de MySQL. Unificar `Profile.Id` vs `User.Id`, convertir fecha inválida a 400 y aplicar ownership/Authorize explícito. |
| Profile Skills/Endorsements | **A** para lectura | Arrays estables y lectura EF; actualmente anónimos. No hay CRUD público. |
| Profile Stats | **B** | Funciona, pero se calcula desde Projects y no usa `profile_stats`; aclarar contrato/id y comportamiento de user inexistente. |
| Projects | **B** | CRUD parcial real (sin DELETE). Validar progress/userId y agregar FK/ownership; actualmente cualquier usuario/anónimo muta todo. |
| Milestones | **C** como módulo independiente | Solo JSON embebido en Project; no hay rutas por milestone, persistencia relacional ni CRUD individual. Puede consumirse dentro de Project. |
| Boards/Board Members | **A** para lectura | Lectura EF estable; datos provienen del seeder en Development. No hay CRUD público. |
| Collaboration Tasks | **B** | CRUD real. Separar `/tasks` de DashboardTask, validar board/project/rangos y corregir PUT inválido 404→400. |
| Dashboard Tasks | **B** | Lectura real por `/tasks` sin filtros, pero colisiona contractualmente con CollaborationTask. Crear ruta propia. |
| Risks | **C** para gestión; **A** para lectura | Solo GET y seeder. No existe create/update/delete/detail. |
| Risk Matrix | **C** para gestión; **A** para lectura | Solo GET; celdas en JSON. |
| Compliance Metrics | **C** para gestión; **A** para lectura | Solo GET; alerts en JSON. |
| Analytics | **A** para lectura | Query service/repository EF reales; sin escritura pública. |
| Reports | **A** para lectura | Query EF real; sin generación/CRUD en API. |
| Resource Planning | **A** para lectura | Query EF real; el seeder corre incluso en Production, lo que requiere ajuste operativo. |
| Dashboard Departments/Schedule | **A** para lectura | Repositorios EF y contratos de lectura. |
| Meetings | **B** | Lectura/create/export/conversión existen; proteger endpoints y validar la integración agreement→task sin FK. |
| ChatHub | **B** | Lectura y comandos reales; IDs/referencias son strings sin FKs y todo es anónimo. |
| User Schedule | **B** | CRUD EF real; agregar FK/ownership por userId y proteger. |
| Support | **B** | Create/update/list reales; proteger y normalizar errores/validación. |
| User Settings | **B** | Singleton real; no está asociado al usuario autenticado y es anónimo. |
| Workspace Selection | **B** | Upsert real; validar User existente y ownership. |
| System Administration | **B** funcional, **no apto para producción** | Lectura/update reales, pero todos los endpoints administrativos son anónimos; `renew` muta mediante GET. |

### Orden recomendado antes de conectar clientes móviles

1. **Bloqueante de seguridad:** aplicar autenticación JWT estándar y retirar `[AllowAnonymous]` salvo sign-in/sign-up y recursos deliberadamente públicos.
2. **Bloqueante de despliegue:** corregir variables Railway y secreto; verificar puerto/build context/migración.
3. **Contrato móvil:** separar Dashboard Tasks y Collaboration Tasks en rutas/responses distintas.
4. **Integridad:** FKs o validaciones explícitas para User/Profile/Project/Board; ownership por claim `Sid` en vez de confiar en `userId` del body.
5. **Validación:** DTO validators, rangos/enums/fechas/longitudes y respuestas Problem Details consistentes.
6. **Funcionalidad faltante:** decidir si Risks y Milestones requieren CRUD completo; hoy solo Risks read-only y Milestones embebidos.
7. **Generación de clientes:** corregir OpenAPI security y respuestas polimórficas antes de generar Retrofit/Ktor/Dio clients.

---

## 6. Verificación realizada

- Se revisaron `Program.cs`, appsettings por ambiente, Dockerfile y csproj.
- Se inventariaron las 66 declaraciones `[Http*]` de todos los controladores.
- Se revisaron DTOs, assemblers, entidades, command/query services y repositorios de Profiles, Projects, TaskCollaboration y RiskCompliance.
- Se revisó `AppDbContext`, todas las llamadas de configuración de bounded contexts, migraciones y `AppDbContextModelSnapshot` (33 entidades).
- Se verificó que no hay declaraciones FK en migraciones.
- Se buscaron stubs (`NotImplementedException`, TODO/FIXME, retornos simulados). No hay stubs explícitos en los flujos auditados; los módulos read-only carecen deliberadamente de command endpoints.
- Se ejecutó `dotnet build --no-restore`: **0 errores, 1 warning NU1903** por `Microsoft.OpenApi 2.4.1`.
- No se ejecutaron requests end-to-end porque el repositorio no incluye una MySQL efímera/configurada para pruebas y el objetivo fue no alterar datos externos.

## 7. Dictamen final

El repositorio no es un backend simulado: hay persistencia EF/MySQL real y servicios funcionales en la mayoría de contextos. No obstante, la arquitectura de seguridad efectiva deja casi toda la API pública, no existe integridad referencial y la configuración Production no es directamente válida para Railway. Para Android/Flutter se puede iniciar integración controlada con los endpoints de lectura y los contratos documentados, pero no se recomienda publicar la API ni habilitar escrituras desde clientes hasta completar al menos los puntos 1–4 del orden recomendado.
