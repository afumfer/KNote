# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Visión general

KNote es un gestor de notas y tareas en C#/.NET 10 con dos frontends sobre la misma capa `Service`: la app de escritorio
WinForms (`ClientWin`) y la app Blazor WebAssembly (`Client`), servida por la API ASP.NET Core `Server`. Dos motores de BD
(Sqlite, SQL Server) detrás de dos implementaciones de repositorio intercambiables (Dapper, EF Core). La Web se despliega en un
servidor (IIS, uno o varios repositorios) o como **KNote Local**: el mismo `Server` en `127.0.0.1`, arrancado por
`KNote.Launcher`; la diferencia es solo la configuración (ver `Server/CLAUDE.md` y `Launcher/CLAUDE.md`).

Cada proyecto grande tiene su `CLAUDE.md` (`Service`, `Server`, `Client`, `ClientWin`, `ClientWin.Tests`, `Launcher`,
`KntIcons`, `KntRedmineApi`). El detalle de cada funcionalidad está en `Docs/Dev/` (ver «Documentación de detalle»).

## Soluciones y comandos

Varios `.slnx`; elige el del área en lugar de compilarlo todo: `KNote.slnx` (la app completa), `KNoteTest.slnx` (`Model`,
`Server` y `Tests`), `KntRedmine.slnx` (ver `KntRedmineApi/CLAUDE.md`).

```powershell
dotnet build KNote.slnx
dotnet run --project Server/KNote.Server.csproj            # API + Client Blazor
dotnet run --project Launcher/KNote.Launcher.csproj -- --data <carpeta de pruebas>   # KNote Local
dotnet publish Launcher/KNote.Launcher.csproj -p:PublishProfile=LocalServerPackage    # paquete de KNote Local (DeployLocalServer/README.md)
dotnet run --project ClientWin/KNote.ClientWin.csproj
dotnet test KNoteTest.slnx                                  # backend
dotnet test KNoteTest.slnx --filter "FullyQualifiedName~NotesTests.SomeTestMethod"
dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "TestCategory!=RequiresRealAiProvider"
```

No hay CI. El `.editorconfig` solo permite `if` de una línea sin llaves (habitual en el código).

## Tests

- **Qué proyecto de tests va en `KNote.slnx`**: solo el que corre sin nada externo (ni `Server` en marcha, ni BD real, ni
  secretos), para que «ejecutar todo» en la solución principal no falle por el entorno: hoy `ClientWin.Tests`. `Tests` va en
  su propia solución porque sus `WebApiIntegrationTests` necesitan un `Server` (y no se arranca con `Development`, ver «Trampas
  conocidas»). Un proyecto de tests nuevo sigue el mismo criterio.
- **`Tests/` (`KNoteTest.slnx`)**, backend. Dónde va cada test: reglas puras de `Model/Core` en `Tests/<Regla>Tests`; servicio
  con repositorio real en `Tests/ServiceTests`; paridad Dapper/EF en `Tests/RepositoryParityTests`; API en proceso
  (`WebApplicationFactory`, sin `Server` externo) en `Tests/InProcessIntegrationTests` (ver `Server/CLAUDE.md`).
- `Tests/WebApiIntegrationTests` necesitan **un `Server` en marcha** en `testsWebApiUrlBase`, con `testsUserName`,
  `testsUserPwd` y, si el usuario vale en varios repositorios, `testsRepositoryId` (los tests nunca eligen uno) en
  `Tests/appsettings.json` o user-secrets (`f25fed7b-9b03-406c-8e4a-b98eb14f5579`). Inician sesión **una vez por ejecución**
  (el `Server` limita los inicios por minuto: 429). Sus datos tienen nombres fijos (`__TEST_..._###__`) y cada clase los borra
  antes y después de cada test (`DeleteNamedAsync`); solo `NotesTests` depende de datos (una nota con «Hopper»).
- `SqlServerDatabaseCreationTests` necesita un SQL Server: `KNOTE_TEST_SQLSERVER` (p. ej. `.\SQLEXPRESS`); sin ella, se omite.
- **`ClientWin.Tests/`** (`KNote.slnx`), sin `Server` ni BD real: ver `ClientWin.Tests/CLAUDE.md`. La categoría
  `RequiresRealAiProvider` (llamadas reales a proveedores de IA) no corre por defecto.
- Un test que mira la base de datos tras un trabajo del motor espera a que **termine** (estado `Scheduled` o
  `CompletionAsync`), no a que empiece.

## Arquitectura

```
Model  (hoja: DTO en Model/Dto, reglas puras en Model/Core, RepositoryRef, AppUserSettings/AppUserState)
  ├─ Repository (interfaces) ─┬─ Repository.Dapper
  │                           └─ Repository.EntityFramework (KntDbContext, Entities/, KntSchemaUpdater)
  ├─ MessageBroker ─ MessageBroker.RabbitMQ
  ├─ Service (→ Repository*, MessageBroker*)
  │    ├─ KNote.Ai (Ai/)        proveedores de IA, turno del asistente, herramientas; todos los paquetes NuGet de IA
  │    ├─ KNote.Reports (Reports/) informes HTML y CSV de las dos apps
  │    └─ ClientWin (→ KNote.Ai, KNote.Reports, HtmlEditorControl, KntEditViewControl, KntIcons, KntScript)
  └─ Client (Blazor WASM; habla con Server por HTTP, solo referencia Model)
Server → Client, Model, Service, KNote.Ai, KNote.Reports
```

`KntScript`, `KntIcons` y `KNote.Launcher` son hojas.

- **Las UIs no tienen lógica de negocio**: está en `Service` y en los SmartDTO de `Model/Dto` (compartidos). UIs, controladores
  y lógica entre dominios usan **solo `IKntService`**, nunca un repositorio.
- `ClientWin` llama a `Service` **en el mismo proceso** (`Store` → `ServiceRef` → `IKntService`, sin DI); `Client` no referencia
  `Service` ni `Repository` y llega a él por HTTP a través de los controladores de `Server`, una capa fina sobre `IKntService`
  que responde siempre `Result<T>`. Las dos UIs siguen el mismo diseño (un `Store`, casos de uso, presentación).
- **ORM intercambiable**: `RepositoryRef` (`Orm` = `Dapper`/`EntityFramework`, `Provider`, `ConnectionString`) se decide en un
  único punto, `Service/Core/KntRepositoryFactory.Create`, que antes pasa por `KntSchemaUpdater.EnsureUpToDate`: **solo EF crea
  y actualiza el esquema**, sea cual sea el ORM. En Sqlite pone la BD en modo WAL (sin él, las escrituras concurrentes del
  `Server` fallaban con «database is locked»). **Abrir un repositorio nunca crea su base de datos de SQL Server** (un nombre mal escrito
  dejaría una vacía): solo al pedirlo, con `KntRepositoryFactory.CreateDatabase` (`ServiceRef`, `createDatabase: true`).
- `KNote.Ai` es lo común de la IA de las dos apps (ver `Docs/Dev/Atlas-asistente.md`). Las versiones de los paquetes de IA se
  suben **solo ahí**, y después se pasan los smoke tests `RequiresRealAiProvider` (`ClientWin.Tests/CLAUDE.md`).
- `Service` (comandos, autorización por comando, reglas de guardado): ver `Service/CLAUDE.md`.

## Reglas transversales

- **Capacidad nueva**: `Model/Dto` → interfaz de `Repository` → **`Repository.Dapper` y `Repository.EntityFramework`** (con su
  test de paridad) → `Service` (comando con su rol) → `Server/Controllers` y/o `Service/ServicesCommands` (KntScript) → las UIs.
- **Reglas puras en `Model/Core` y su versión SQL en los repositorios** (panel de tareas, selección, historial…): **si cambia
  una regla, cambian las dos**; hay tests que comparan ambas.
- **Columnas fuera del modelo de EF**: `KLogs.PreviousContent` y `Resources.ExtractedText` no están en el modelo ni en las
  consultas de siempre; las leen métodos propios del repositorio. No las añadas al modelo.
- **Transacciones**: explícitas de la conexión (`BeginTransaction`). En Sqlite un `TransactionScope` no protege nada (sus
  conexiones no se enlistan; comprobado).
- **Notas del sistema** (`KntConst.SystemNoteTypeNames`, `IsSystemNoteType`, `SystemFolderNames`: sesiones de IA, chat room,
  filtros de notas guardados, notas de KNote Atlas): fuera del índice semántico, de las herramientas del asistente, de la búsqueda de recursos, del panel de
  tareas, de las citas `#123`, del historial y de las relaciones sugeridas. Un uso nuevo de las notas las excluye igual.
- **Tipos del sistema** (`Model/Core/SystemTypes`: tipos de nota y de relación que empiezan por `@`): las personas no los crean, cambian ni
  borran, y un tipo nuevo de KNote va en ese catálogo con su descripción. **No es lo mismo que `IsSystemNoteType`**. Ver `Docs/Dev/Notas.md`.
- **Notas de KNote** (extracciones y fichas de la base de conocimiento, `NoiseRules.KNoteNoteTypeNames`): no son del sistema (se indexan y
  se citan), pero **ninguna tarea de la IA las lee como fuente**. Una ficha editada a mano solo se vuelve a escribir con «Rewrite», su
  sección «People's notes» no se cambia nunca, y nada entra en el glosario sin que lo acepte una persona. Ver
  `Docs/Dev/Atlas-conocimiento.md`.
- **Lo que escribe una persona nunca lo pisa la IA**, y describir o leer un recurso nunca cambia la fecha de modificación de la nota.
- **Texto de la IA con CR LF**: todo lo que KNote guarda escrito por la IA pasa por `Model/Core/TextLineEndings.ToCrLf` en el
  punto de guardado del `Service`. No `ReplaceLineEndings`, que también cambiaría el `\f` que separa las páginas de un documento.
- **HTML de las notas**: siempre saneado con `Service/Core/KntHtmlSanitizer`, las mismas reglas en las dos apps (ver
  `Docs/Dev/Notas.md`). Mermaid: **una sola copia** en `Client/wwwroot/lib/mermaid/`, que `ClientWin` enlaza.
- **Abrir una nota por número** (citas `#123`) siempre por `IKntNoteService.GetCitedNoteAsync`, que no da las notas del sistema.
- **Un trabajo nuevo de fondo es un `IKntJob` registrado en el motor** (`Service/Jobs/KntJobEngine`, común al `Server` y a
  `ClientWin`), nunca un temporizador o un `Task.Run` propio (ver `Docs/Dev/Trabajos-en-segundo-plano.md`).
- **La búsqueda nunca indexa dentro de la petición**; un comando nuevo que cambie lo que se indexa de una nota tiene que
  marcarla (ver `Service/CLAUDE.md`).
- **Identidad del repositorio**: `DB_REPOSITORYID` (un `Guid` por BD, la clave de un repositorio en las apps) y
  `DB_REPOSITORYNAME` en `SystemValues`; viven en la BD, nunca en la configuración. La compatibilidad con el antiguo alias lleva
  el marcador `LEGACY(repository-alias)`.
- **Textos de la interfaz** (ver `Docs/Dev/Localizacion.md`): un texto nuevo que ve la persona va en el `Resources\XxxTexts.resx`
  del área, en inglés, **con sus traducciones** en el mismo commit; con `{n}`, nunca concatenado; nada compara un mensaje para
  decidir. Lo que va al LLM, los logs y los marcadores que el código busca, en inglés y fuera de los recursos.
- **Manuales**: si cambia algo de cara al usuario, `Docs/Manual.md` y `Docs/Manual_es.md` (en la raíz del repositorio), con la
  convención bilingüe de siempre.

## Trampas conocidas

- **`Server` con `ASPNETCORE_ENVIRONMENT=Development`** carga los user-secrets, cuya lista `Repositories` manda sobre las
  variables `RepositoryRef__*`: una prueba E2E escribiría en las BD reales. Prueba con otro entorno (`Local` y `Local__DataPath`).
- **`ClientWin` y `Store.SaveConfig()`** escriben en la configuración real del usuario (`%LocalAppData%\KNote`): un test o un
  programa de pruebas nunca debe guardar ahí (ver `ClientWin.Tests/CLAUDE.md`).
- **SkiaSharp** (en `KNote.Ai`): `Directory.Build.targets` quita sus símbolos y los sistemas que KNote no usa (sin eso el `Server`
  publicado pesa casi el triple); una versión nueva se prueba también publicada.
- **`_framework/dotnet.js`** de .NET 10 lleva la configuración de arranque de la Web: una copia vieja (caché del navegador o
  `.gz` de una compilación incremental) impide arrancar. Ver `Server/CLAUDE.md` y `Client/CLAUDE.md`.
- **Saltos de línea**: los ficheros usan CR LF; `sed -i` los quita (edita con la herramienta de edición o con perl).
- Un comportamiento de `ClientWin` que el código no explica puede ser una compilación vieja: Clean + Rebuild antes de buscar.

## Configuración de `ClientWin`

Dos ficheros (`KNoteData.config`, ajustes del usuario con secretos cifrados con DPAPI; `KNoteState.config`, lo que recuerda la
app), modelo en `Model/Config`, E/S y cifrado en `ClientWin/Core`. **Antes de tocarla lee «Configuración persistida» en
`ClientWin/CLAUDE.md`**: el formato antiguo se sigue migrando y su lector (`AppConfigV1`) no se cambia.

## Documentación de detalle (`Docs/Dev/`)

No se carga sola: **léela antes de tocar** lo que dice cada línea. Ver `Docs/Dev/README.md`.

| Documento | Léelo antes de tocar |
|---|---|
| `Docs/Dev/Autorizacion-y-cuentas.md` | roles, `[KntAuthorize]`, usuarios, contraseñas, tokens, sesión por repositorio |
| `Docs/Dev/Notas.md` | guardar una nota, fecha de modificación, recursos, HTML, Mermaid, citas, alarmas, tareas, notas trazadas, los tipos del sistema (`@`), los filtros guardados y las relaciones de KNote |
| `Docs/Dev/Historial.md` | `KLogs`, historial de notas y estructura, versiones, restaurar, borradas, «Repository changes» |
| `Docs/Dev/Trabajos-en-segundo-plano.md` | el motor de trabajos, sus hosts, el panel «Background jobs», el mantenimiento |
| `Docs/Dev/Atlas-busqueda.md` | índice semántico, búsqueda por significado, notas parecidas, evaluación |
| `Docs/Dev/Atlas-asistente.md` | `KNote.Ai`, sesiones, contexto, herramientas y acciones del asistente, higiene del repositorio, adjuntos, Internet |
| `Docs/Dev/Atlas-documentos-y-resumenes.md` | fotos y documentos, resumen y traducción de documentos, ruido, selección, resumen de un periodo |
| `Docs/Dev/Atlas-conocimiento.md` | extracción de conocimiento, fichas de la base de conocimiento, candidatas, términos propuestos para el glosario |
| `Docs/Dev/Chat-room.md` | el chat room (servicio, hub, las dos apps) |
| `Docs/Dev/KNote-Local.md` | KNote Local en el `Server` y en la Web |
| `Docs/Dev/Web-UI.md` | detalle de la UI de `Client` con Radzen |
| `Docs/Dev/ClientWin-UI.md` | detalle de la UI de `ClientWin` (DPI, modo oscuro, WebView2, informes) |
| `Docs/Dev/Localizacion.md` | los idiomas de la interfaz, los `Resources\XxxTexts.resx`, qué se queda en inglés |
| `Docs/Dev/Pruebas-IA-y-medidas.md` | smoke tests con modelos reales y medidas contra copias de repositorios |

Las especificaciones y decisiones de KNote Atlas, del historial y del motor de trabajos están fuera del repositorio, en
`C:\Dev\KNote-Atlas` (`03-*.md`; las pruebas a mano, en `Guia-evaluaciones.md`).
