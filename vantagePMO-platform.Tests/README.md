# Backend tests

## Ejecutar desde la terminal

Desde la raiz del repositorio, con el SDK de .NET 10:

```powershell
dotnet test .\vantagePMO-platform.sln
```

No hace falta iniciar el backend, el frontend, la app movil ni MySQL. Se reutilizan
xUnit, Reqnroll y EF Core InMemory que ya estaban instalados. Cada prueba con
persistencia usa una base en memoria con nombre unico; no carga appsettings ni
ejecuta Program.cs, seeders de arranque o migraciones.

Para ejecutar un modulo, por ejemplo IAM:

```powershell
dotnet test .\vantagePMO-platform.sln --filter "FullyQualifiedName~vantagePMO_platform.Tests.Iam"
```

Los otros namespaces son `Profiles`, `Projects`, `Tasks`, `Risks`, `Settings` y
`Analytics`. El filtro de Analytics tambien incluye las pruebas anteriores.

## Alcance

- IAM: transformacion de registro e inicio de sesion, confirmacion de password,
  campos obligatorios, fechas, credenciales, usuario duplicado, rollback cuando
  falla la creacion de perfil y tokens validos, expirados, malformados o firmados
  con otra clave. Las claves y credenciales de los tests son ficticias.
- Profiles: formatos de fecha, fechas imposibles, actualizaciones sin fecha,
  emails invalidos, userId invalido y busqueda por userId distinto al ID del perfil.
- Projects: normalizacion y valores opcionales, filtro por propietario y orden por ID.
- Tasks: defaults del assembler y agregado, progreso segun completed,
  persistencia y rechazo de titulos vacios al crear o actualizar.
- Risks: defaults del assembler, actualizacion parcial de severidad y filtro
  por segmento con normalizacion de mayusculas y espacios de entrada.
- Settings: defaults, creacion y actualizacion sin duplicados, aislamiento entre
  usuarios, actualizacion parcial, IDs invalidos y compatibilidad con Id/Theme.
- Analytics: portafolio vacio, proyectos sin tareas, tareas completadas y pendientes,
  progreso promedio, clasificacion de riesgos y filtro por propietario.

Hay pruebas unitarias de objetos y assemblers, y pruebas de servicios,
repositorios y controller de Settings con EF InMemory. Estas ultimas verifican
la colaboracion entre componentes, pero no prueban HTTP, middleware, SQL de
MySQL, foreign keys, indices unicos ni transacciones de una base relacional.

La validacion sintactica del email pertenece a `Profiles.EmailAddress`, por eso
se prueba en Profiles. No existe una regla de longitud minima de password en
IAM: no se agrega una regla nueva ni una prueba que afirme que ya existe.
El rechazo del perfil en el test de rollback de IAM se simula explicitamente;
ese test verifica la limpieza del usuario, no la validacion del email.

No se cambian archivos de produccion, rutas de controllers ni migraciones.

## Commits sugeridos

Ejecuta estos bloques manualmente desde la raiz, en este orden. El primer commit
incluye el helper compartido que requieren los modulos siguientes. No uses
`git add .` si tienes otros cambios que no quieras incluir.

### 1. Setup

```powershell
git add -- vantagePMO-platform.sln vantagePMO-platform.Tests/Support/TestDb.cs vantagePMO-platform.Tests/README.md
git diff --cached
git commit -m "test(setup): link test project and add isolated database helper"
```

### 2. IAM

```powershell
git add -- vantagePMO-platform.Tests/Iam/AuthenticationResourceTests.cs vantagePMO-platform.Tests/Iam/UserCommandServiceTests.cs vantagePMO-platform.Tests/Iam/TokenServiceTests.cs
git diff --cached
git commit -m "test(iam): cover authentication validation and token scenarios"
```

### 3. Profiles

```powershell
git add -- vantagePMO-platform.Tests/Profiles/ProfileTests.cs
git diff --cached
git commit -m "test(profiles): cover birth date formatting and user lookup"
```

### 4. Projects

```powershell
git add -- vantagePMO-platform.Tests/Projects/ProjectTests.cs
git diff --cached
git commit -m "test(projects): cover creation filtering and sorting"
```

### 5. Tasks

```powershell
git add -- vantagePMO-platform.Tests/Tasks/CollaborationTaskTests.cs
git diff --cached
git commit -m "test(tasks): cover defaults and title validation"
```

### 6. Risks

```powershell
git add -- vantagePMO-platform.Tests/Risks/RiskTests.cs
git diff --cached
git commit -m "test(risks): cover defaults severity updates and segment filtering"
```

### 7. Settings

```powershell
git add -- vantagePMO-platform.Tests/Settings/UserSettingsTests.cs
git diff --cached
git commit -m "test(settings): cover user preferences upsert"
```

### 8. Analytics

```powershell
git add -- vantagePMO-platform.Tests/Analytics/LiveSummaryTests.cs
git diff --cached
git commit -m "test(analytics): cover live summary edge cases"
```

## Verificacion local

La suite completa paso con 82 casos, sin fallos ni omisiones. El entorno de
Codex requirio ejecutar dotnet test fuera del sandbox para que MSBuild iniciara
el proceso auxiliar de Reqnroll; no fue necesario modificar su configuracion.
La restauracion emitio NU1900 por falta de acceso al consultar vulnerabilidades:
las pruebas pasaron, pero eso no confirma una auditoria de dependencias exitosa.
