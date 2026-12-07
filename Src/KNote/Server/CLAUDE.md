# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this project
(`Server`, el backend ASP.NET Core de la versión Web de KNote). Ver también el `CLAUDE.md` de la raíz del repo
para el contexto general (patrón Repository, capa Service, autorización por comando) y `Client/CLAUDE.md`
para el frontend Blazor que consume esta API.

## Papel de `Server`

Un único proceso ASP.NET Core que:

- expone la **API REST** (`Controllers/`, rutas `api/[controller]`) que usa `Client`;
- expone el **hub SignalR** del chat room (`Hubs/ChatHub`, en `/chathub`; ver «Chat room»);
- **hospeda la app Blazor WebAssembly** `Client` (`UseBlazorFrameworkFiles` + `MapFallbackToFile("index.html")`),
  todo bajo la base `/KNote` (`app.UsePathBase("/KNote")`, a juego con `<base href="/KNote/">` de `Client`).

`Server` es, igual que `ClientWin`, **un consumidor de la capa `Service`**: la lógica de negocio está en
`Service` (comandos de `Service/ServicesCommands`) y en los SmartDTO de `Model/Dto`, compartidos por ambos
desarrollos. **Los controladores son una capa fina**: traducen HTTP ↔ llamada a `IKntService` ↔ `Result<T>`,
sin reglas de negocio. Si algo debe comportarse igual en la Web y en el escritorio, va en `Service`, no aquí.

```
Client (I*WebApiService) ──HTTP/JWT──► XxxController ──► IKntService.Xxx ──► comando ──► IKntRepository
```

## Arranque (`Program.cs`, `Helpers/KntExtensions.cs`)

- Configuración: secciones `AppSettings` (`Helpers/AppSettings`: `Secret` del JWT, `ActivateMessageBroker`,
  `MountResourceContainerOnStartup`), los repositorios (ver "Repositorios") y `ai` (proveedores del asistente de IA,
  ver "Asistente de IA").
- `KntAddAiAssistant` registra lo del asistente de IA: `AiConfig` enlazado a la sección `ai` **al usarse** (no
  leído al arrancar como `AppSettings`/`RepositoryRef`, así los tests en proceso pueden sobrescribirlo),
  `Ai/AiProvidersCatalog` e `Ai/IAiChatClientProvider` (singletons).
- `KntRepositories.OpenAsync` abre los repositorios al arrancar y `KntAddServices` registra el registro (singleton) y
  el `IKntService` de cada petición (`Scoped`), el del repositorio de la sesión (ver "Repositorios").
- Autenticación JWT bearer (clave simétrica `AppSettings.Secret`, sin validar issuer/audience,
  `ClockSkew = 0`), `AddAuthorization`, SignalR, compresión de respuesta, NLog (`nlog.config`, logs en `Log/`, rutas
  con `/` para que valgan en cualquier sistema).
- **CORS** (`Helpers/KntCors`, sección `Cors:AllowedOrigins`): vacía por defecto, sin orígenes cruzados (`Client` es del
  mismo origen; `ClientWin` y los tests no son navegadores, CORS no les aplica); `"*"` = cualquier origen. `UseKntCors`
  va entre `UseRouting` y `UseAuthentication`.
- **Tras un proxy inverso** (`Helpers/KntForwardedHeaders`, sección `ForwardedHeaders`: `Enabled`, `KnownProxies`,
  `KnownNetworks` en CIDR, `ForwardLimit`): desactivado por defecto (en IIS, ANCM ya da la dirección y el esquema del
  cliente). Activado, `UseForwardedHeaders` es el primer middleware y aplica `X-Forwarded-For/Proto/Host` de los
  proxies de confianza (siempre los de loopback, más los configurados): sin él, el límite de inicios de sesión por
  dirección (`KntRateLimits`) sería uno para todos y las URLs construidas desde la petición (`LocalFileStore`, `ChatHub`)
  llevarían el esquema y el host del proxy. Tests en `ProxyAndCorsInProcessTests`. Para el hub (`ChatRoomHubContract.Path`) el token también se lee del
  parámetro `access_token` (`JwtBearerEvents.OnMessageReceived`): WebSockets y SSE no envían la cabecera
  `Authorization`. `ChatRoomManager` se registra como singleton. `JwtBearerEvents.OnTokenValidated` rechaza los
  tokens sin repositorio (`knt_repo`) o de uno que no está en `KntRepositories`, y los de huella de contraseña que ya
  no es la del usuario en ese repositorio (ver "Autorización"). Lo comprueba con un servicio del repositorio del token
  creado por el registro, **nunca con el `IKntService` de la petición**: aún no hay `HttpContext.User` y quedaría el del
  repositorio por defecto para toda la petición.
- `KntAddPasswordReset` (secciones `PasswordReset` y `Email`, `IEmailSender`, `Helpers/KntPasswordResetMail`) y
  `KntAddRateLimits` (`Helpers/KntRateLimits`, sección `RateLimits`; `UseRateLimiter` tras `UseRouting`), ver
  "Cuentas de usuario".
- `KntAddAlarms` (`Helpers/KntAlarms`, sección `Alarms`): `AlarmsConfig` enlazado al usarse y `EmailAlarmsJob` (singleton,
  un trabajo del motor), ver "Alarmas".
- `KntAddJobs` (`Helpers/KntJobs`): **el motor de trabajos del `Server`** (`KntJobsService`, singleton y hosted service, dueño de un
  `KntJobEngine` con `ServerJobHost`; ver «Trabajos en segundo plano» en el `CLAUDE.md` raíz). Registra los trabajos de KNote
  (`HistoryPurgeJob`, a las 03:00 y al abrir cada repositorio, también tras `ReloadAsync`; `EmailAlarmsJob`; `IndexRefreshJob`, la puesta al
  día del índice que pide una búsqueda) y KNote Atlas los suyos
  (`KntAtlasJobs`); se arranca y se para con el `Server` (parar cancela la cola, espera lo que corre y suelta los testigos). El host da los
  repositorios de `KntRepositories` (leídos en cada tic), un servicio por uso (sin usuario o el de quien lo pidió, origen `KNote`, con los
  modelos de embeddings y el lector de documentos del `Server`; el motor lo libera y el host lo cierra) y un id de instalación estable
  (`KntInstallationId`: el equipo y la carpeta de la app). Va antes de `KntAddAtlasJobs`. **T.2b**: `ServerIndexRefresher` (el
  `IKntIndexRefresher` que `KntAddServices` pone en el servicio de cada petición: la búsqueda encola `IndexRefreshJob` con el usuario de la
  petición, J6); cada cambio de un trabajo va a la Web por `Hubs/JobsHub` (`/jobshub`, `[Authorize]`, un grupo por repositorio,
  `JobsHubContract`; el token en `access_token`, como el chat); `JobsController` (`api/jobs`, cualquier usuario con sesión): `GET` (lo que corre
  y espera en el repositorio de la sesión, `JobPanelRules.Now`) y `POST cancel/{jobId}` (quien lo pidió o un Admin, `JobPanelRules.CanCancel`; un
  trabajo de otro repositorio o que ya no está, 400). Tests en `Tests/InProcessIntegrationTests/JobsInProcessTests`.
  **T.3b** (la pestaña *Scheduled*, ver el `CLAUDE.md` raíz): `GET api/jobs/scheduled` (cualquier usuario: `JobScheduledRules.Rows` del
  repositorio de la sesión), `POST run/{kind}` («Run now», ProjectManager+; solo un tipo de `KntJobEngine.PeriodicKinds`, si no `JobTexts.NotRunHere`)
  y `GET`/`PUT settings` (Admin: los periódicos del `Server` con sus ajustes o los de serie; al guardar rechaza un tipo desconocido, junta con
  `JobScheduledRules.Merge`, que no guarda uno que queda como sus valores de serie ni toca los de otras instalaciones, y `KntJobEngine.RefreshAsync`).
  `EmailAlarms` se enciende y se programa solo aquí, en el repositorio (T40). `Jobs:AutomaticWork`
  (por defecto `true`, T36): `ServerJobHost.AutomaticWork` lo lee cada vez; apagado, el `Server` no hace el trabajo automático de la
  mesa `Ai` (periódicos y empujones), pero sí lo que pide una persona; la mesa ligera no cambia.
  **T.3c** (el registro, ver el `CLAUDE.md` raíz): sin rutas nuevas. Las ejecuciones de los trabajos del `Server` se anotan en el historial del
  repositorio (el motor, con el servicio de cada ejecución) y la Web las lee con `POST api/history/changes` (`EntityName = Job`): la pestaña *Log*
  y «Repository changes», para cualquier usuario. Los trabajos de KNote Atlas dan su resultado con `KntAtlasOutcomes` (las notas que tocaron).
  **KNote Atlas 3a.1** (ver el `CLAUDE.md` raíz): registra `IndexMaintenanceJob` (apagado de serie; se enciende en *Background jobs* › *Scheduled* ›
  *Settings ...*); `ServerIndexRefresher.Nudge` lo empuja a 5 min con cada nota guardada desde la Web; con el mantenimiento activo, la puesta al día
  que `KntAtlasJobs` lanzaba tras un resumen o los recursos (`IndexAfter`) es un empujón inmediato si este `Server` tiene su testigo, y nada si lo
  tiene otra instalación. Sin rutas nuevas: la búsqueda (`api/semantic/search`, `notes/{id}/similar`, la selección) lleva `IndexMaintainedBy`.
  **3a.2**: `KntAtlasJobs` registra `ResourcesMaintenanceJob` (las fotos y los documentos, apagado de serie, de noche) con los proveedores de chat
  de `AiProvidersCatalog` (el LLM recomendado del repositorio, sin reserva) y `IAiChatClientProvider`; cuando hizo algo, `IndexAfter`. Sin rutas nuevas.
- **Raíz de contenido** = carpeta de la aplicación (`AppContext.BaseDirectory`, `KntLocal.ContentRootPath`) salvo en
  `Development` (la del proyecto): arrancado por el sistema, un servicio o el lanzador, el directorio de trabajo puede
  ser otro y la app saldría en blanco. En IIS no cambia nada (ANCM ya usa esa carpeta).
- `AppSettings:UseHttpsRedirection` (por defecto `true`): HSTS y la redirección a HTTPS; `false` en KNote Local.
- **KNote Local** (`Server/Local`): solo si hay carpeta de datos (`KntLocalData.FromEnvironment`), ver "KNote Local".
- Los estáticos de `Client` (`UseStaticFiles` y `MapFallbackToFile("index.html")`) se sirven con
  `Cache-Control: no-cache`: sus URLs no cambian entre versiones (`index.html`, `css/*.css`,
  `KNote.Client.styles.css`) y sin esa cabecera el navegador sigue usando los antiguos tras un despliegue (HTML
  nuevo con CSS viejo). Con `no-cache` revalida por ETag y recibe `304` si no han cambiado. **También `_framework`**: desde .NET 10,
  `_framework/dotnet.js` (siempre esa URL) lleva la configuración de arranque con los nombres con huella y los hashes de los
  ensamblados, y uno guardado de una compilación o versión anterior pide ensamblados que ya no están (la app no arranca; en Visual
  Studio, el depurador se para en `dotnet.js`). Los ensamblados ya los pide así el cargador. Las opciones están en
  `KntExtensions.KntClientStaticFileOptions`; test en `ClientStaticFilesInProcessTests` (sobre las opciones: el host de los tests no sirve
  los ficheros de `Client`).
- `IFileStore` → `LocalFileStore` (ficheros en disco; solo lo usa ya la acción obsoleta `NotesController.SaveFile`).
  `KntAddResourcesStaticFiles`, solo si `MountResourceContainerOnStartup`, monta como estáticos la carpeta de recursos
  de cada repositorio cuya `ResourcesContainerRootUrl` es una ruta de este host (`/...`).
- `KntConfigureMessageBroker`: experimental, crea un `KntService` propio con RabbitMQ si `ActivateMessageBroker`, solo
  para el repositorio por defecto.

## Repositorios (`Helpers/KntRepositories`)

Un `Server` sirve uno o varios repositorios; **una sesión está en uno** (claim `knt_repo` del token,
`KntConst.RepositoryClaimType`, con su `RepositoryId`), y los controladores y las páginas no saben nada de ello.

- **Configuración**: la lista `Repositories` (cada uno, los campos de `RepositoryRef` más `IsDefault`;
  `KntRepositoryConfig`, solo en `Server`) o, si está vacía, la sección `RepositoryRef` (un solo repositorio: forma
  permanente, la del despliegue IIS y la de los tests). `appsettings.json` lleva `"Repositories": []` para no tapar el
  `RepositoryRef` de los user-secrets. Con `RepositoryRef`, `Name` vacío toma el antiguo `Alias`
  (`LEGACY(repository-alias)`). Ejemplo (en user-secrets o variables `Repositories__0__ConnectionString`...):

  ```json
  "Repositories": [
    { "Name": "Work", "Orm": "EntityFramework", "Provider": "Microsoft.Data.SqlClient", "ConnectionString": "...",
      "ResourcesContainer": "NotesResources", "ResourcesContainerRootPath": "", "ResourcesContainerRootUrl": "",
      "IsDefault": true },
    { "Name": "Personal", "Orm": "Dapper", "Provider": "Microsoft.Data.Sqlite", "ConnectionString": "Data Source=D:\\KNote\\Personal.db",
      "ResourcesContainer": "NotesResources", "ResourcesContainerRootPath": "D:\\KNote\\PersonalResources",
      "ResourcesContainerRootUrl": "/PersonalResources" }
  ]
  ```
- **Al arrancar** (`OpenAsync`), cada uno se abre (`KntRepositoryFactory` → `KntSchemaUpdater`) y se lee su
  `RepositoryId`. Se dejan fuera, con el error en el log y sin impedir que arranquen los demás: el que no se puede abrir
  (no se reintenta: hay que reiniciar), una copia de otro (mismo `RepositoryId`, como `ClientWin`) y uno cuyos recursos
  (carpeta `RootPath` + `ResourcesContainer`, o su URL) serían los de otro. Sin ninguno, el `Server` no arranca. El
  predeterminado es el `IsDefault` (el primero si hay varios) o, si no hay o no se abrió, el primero. Los nombres no se
  guardan: se leen de cada base de datos (un Admin los cambia).
- **Por petición** (`KntAddServices`): `CreateService(ForUser(HttpContext.User), ...)`: el repositorio del token o,
  sin usuario (Home pública, login, registro, olvidé/restablecer contraseña), el predeterminado. Cada petición recibe
  **una copia** del `RepositoryRef`, con la carpeta (`wwwroot`) y la URL (`{Scheme}://{Host}{PathBase}`) de los
  recursos de este host si la configuración no las da: antes cada controlador las escribía en un `RepositoryRef`
  compartido, y la primera URL se quedaba para siempre. Para varios repositorios, cada uno necesita su `RootPath` y su
  `RootUrl` (solo uno puede usar el `wwwroot`): `ResourcesContainer` es el guardado en esa base de datos (lo comparte
  con `ClientWin`). En IIS, cada repositorio con su directorio virtual (o el montaje de `MountResourceContainerOnStartup`)
  y la identidad del pool con permisos en su carpeta.
- Tests: `Tests/InProcessIntegrationTests/KntRepositoriesTests` (sin host) y `MultiRepositoryInProcessTests`.
- `public partial class Program { }` al final existe para `WebApplicationFactory<Program>` de `Tests`: no lo
  quites.

## Patrón de un controlador

Todos siguen la misma plantilla (ver `NoteTypesController`, `FoldersController`):

```csharp
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class FoldersController : ControllerBase
{
    public FoldersController(IKntService service, IHttpContextAccessor httpContextAccessor, ILogger<FoldersController> logger)
    {
        _service = service;
        _service.Logger = logger;
        _service.UserIdentityName = httpContextAccessor.HttpContext.User?.Identity?.Name;
        _logger = logger;
    }

    [HttpPost]
    [HttpPut]
    [Authorize(Roles = "Admin, ProjectManager")]
    public async Task<IActionResult> Post([FromBody] FolderDto folder)
    {
        try
        {
            var resApi = await _service.Folders.SaveAsync(folder);
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, ...);
            var resApi = new Result<FolderDto>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }
}
```

- **Contrato de respuesta**: el cuerpo es **siempre un `Result<T>`**, también en los `BadRequest`. `Client`
  (`BaseService.ProcessResultFromHttpResponse`) lee ese cuerpo sin mirar el código de estado para mostrar al
  usuario el motivo real (p. ej. "no se puede borrar este tipo: N notas lo usan"). No devuelvas
  `BadRequest()` vacío, `Problem(...)` ni un string. Excepciones: `UsersController.Login`/`Register`, que
  devuelven `UserTokenDto` (`success`, `token`, `error`); `ChangePassword` y `ResetPassword` devuelven un
  `Result<UserTokenDto>` con el token nuevo.
- Errores en el `catch`: `ex.ToApiErrorMessage()` (`Helpers/ExceptionExtensions`; la capa `Service` envuelve
  las excepciones en `KntServiceException`, así que se devuelve el mensaje de la causa raíz).
- `_service.UserIdentityName` se fija en cada controlador con el usuario del JWT: es la identidad del usuario
  para la capa `Service` (`GetCurrentUserAsync`, rol en el repositorio). No lo olvides en un controlador nuevo.
- Si un DTO nuevo necesita valores por defecto de negocio, que los ponga `Service` (`_service.Xxx.NewAsync()`)
  y se expongan con un `GET api/xxx/new`, como `NotesController.New`, en lugar de construirlos en `Client`.

## Autorización

- Se hace **en los controladores** con `[Authorize]` a nivel de clase + `[Authorize(Roles = "...")]` por acción
  (lectura abierta a cualquier usuario autenticado; escritura con rol). `[AllowAnonymous]` solo en `Login`,
  `Register`, `ForgotPassword`, `ResetPassword` y lo que muestra la Home pública de `Client`:
  `NotesController.HomeNotes` (las notas de Home o, con `?folderId=`, de una carpeta hija directa de Home; cualquier
  otra la rechaza `Service`,
  `KntNotesHomeFolderAsyncCommand`), `FoldersController.HomeChildren` (las carpetas hijas directas de Home) y
  `SystemValuesController.RepositoryName` (el nombre del repositorio, `DB_REPOSITORYNAME`). Lo que se ve ahí es
  público: no amplíes esa zona sin decidirlo.
- Nombres de rol de `EnumRoles` (`Model/KntRoles.cs`): `Guest`, `Staff`, `ProjectManager`, `Admin`. En ASP.NET
  **no son jerárquicos**: enumera todos los roles permitidos.
- La autorización por comando de `Service` (`[KntAuthorize]`) **está apagada en `Server`**
  (`IKntService.EnforceAuthorization = false`, ver `CLAUDE.md` raíz): aquí el único filtro son estos
  atributos. Al añadir o cambiar un endpoint, alinea su rol con el `[KntAuthorize]` del comando que invoca
  (y con el `[Authorize(Roles)]` de la página de `Client` que lo usa), para que Web y escritorio permitan lo
  mismo.
- El token lo emite `UsersController.BuildTokenAsync` para un repositorio: claims `Name` (UserName), `UniqueName`
  (email), `Jti`, `knt_repo` (el `RepositoryId`) y un `Role` por cada valor de `User.RoleDefinition` en **ese
  repositorio** (separado por comas); HS256 con `AppSettings.Secret`; caduca en un año. El rol de un usuario que se
  registra lo decide `Service` (`Users.RegisterAsync`), no el cuerpo de la petición. Un token sin `knt_repo` (de antes
  del multirepositorio) se rechaza: tras actualizar, todos vuelven a entrar una vez (también el chat de `ClientWin`).
- **Sesiones cerradas al cambiar la contraseña**: el token lleva también `knt_pwd`, la huella de la contraseña del
  usuario en su repositorio (`Users.GetPasswordStampAsync`, `KntPasswordHasher.Stamp`), y `OnTokenValidated` rechaza el
  que no la lleva o no coincide (API y hub). `Helpers/KntPasswordStamps` las cachea un minuto por repositorio y
  usuario: lo que cambia la contraseña aquí la olvida al momento (`BuildTokenAsync` la relee, `SetPassword` y
  `ChangePassword` la olvidan en cada repositorio donde cambia); un cambio desde `ClientWin` sobre la misma BD cuenta en
  un minuto como mucho.

## Cuentas de usuario (`UsersController`)

- **Iniciar sesión** (`POST api/users/login`, `UserCredentialsDto`), en dos pasos: sin `RepositoryId`, las credenciales
  se comprueban en cada repositorio; válidas en uno, su token; en varios, `success = false`, sin token, con
  `UserTokenDto.Repositories` (solo donde valen: a un anónimo no se le dice qué repositorios hay) y un `error` que
  entiende un cliente antiguo; el cliente vuelve a enviar las credenciales con el `RepositoryId` elegido (no hay
  ticket: no aporta nada frente a quien ya tiene la contraseña). Con `RepositoryId`, solo ahí ("User not
  authenticated" si no valen o no existe). El límite de intentos es el mismo: el paso 1 verifica un hash por
  repositorio, y elegir cuesta una petición más.
- **Registro** (`Register`, anónimo): en el repositorio por defecto. El alta por un Admin (`POST api/users`) es en el
  de su sesión.
- `GET/PUT api/users/me` (perfil, **solo en el repositorio de la sesión**: el mismo nombre de usuario en otro
  repositorio puede ser otra persona, y guardar el perfil no pide la contraseña) y `POST api/users/me/password`
  (cambio, devuelve el token nuevo): cualquier usuario autenticado, siempre su propia cuenta
  (`Users.GetProfileAsync`...). El cambio de contraseña, como en `ClientWin`, primero en el repositorio de la sesión
  (si falla, nada más) y después en los demás donde la contraseña actual abre ese usuario (las mismas credenciales, la
  misma persona); `UserTokenDto.Notice` dice dónde cambió y dónde no pudo (solo entre esos). `PUT api/users/{id}/password`:
  un Admin pone la contraseña de otro (`UserSetPasswordDto`), en el repositorio de su sesión.
- **Olvidé mi contraseña**: `POST api/users/forgot-password` (`UserForgotPasswordDto`, usuario o email) responde
  siempre lo mismo y, por cada repositorio donde hay ese usuario con correo, un token de
  `Users.CreatePasswordResetAsync` (firmado con `AppSettings.Secret`; lleva el `RepositoryId` y solo vale en él,
  `KntPasswordResetToken` v2 de `Service`). Se agrupan por **usuario y correo** (lo que prueba quién pide es el buzón:
  la cuenta de otro repositorio con el mismo nombre y otro correo puede ser otra persona y recibe su propio enlace en su
  dirección) y `KntPasswordResetMail` envía en segundo plano (la respuesta tarda lo mismo) **un correo con un solo
  enlace** por grupo, `{PasswordReset:PublicBaseUrl}reset-password?token=...`, que dice en qué repositorios se pondrá la
  contraseña. El token del enlace (`KntPasswordResetLinkToken`) es la lista de los tokens de cada repositorio, sin firma
  propia (cada uno la lleva). `PublicBaseUrl` se configura, nunca sale de la petición (su `Host` se puede falsear). Sin
  `PublicBaseUrl`, `Email:Host` o `Email:FromAddress` responde que no está disponible.
  `POST api/users/reset-password` (`UserResetPasswordDto`) pone la contraseña en cada repositorio del enlace (olvida sus
  huellas): en uno, devuelve su token; en varios, `Repositories` y `UserName` sin token (`Client` entra como en el segundo
  paso del login); `Notice` dice dónde no se pudo (p. ej. la contraseña cambió allí mientras tanto). Si no se pudo en
  ninguno, un 400 con el motivo (la política de contraseñas es la misma en todos: el mismo usuario).
- **Límites** (`[EnableRateLimiting]`, por dirección IP, ventana fija): `Login` (`RateLimits:SignInPerMinute`, 10) y
  forgot/reset (`RateLimits:PasswordResetPerHour`, 10). El 429 lleva un cuerpo que se lee como `Result<T>` y como
  `UserTokenDto`. `Register` no está limitado (los tests en proceso registran muchos usuarios).

## Recursos de notas y descripciones

- `ResourcesContainerRootPath`/`RootUrl` vacíos en la configuración son los del host (`wwwroot` y la URL de la
  petición), puestos por `KntRepositories.CreateService` en la copia del `RepositoryRef` de cada petición (ver
  "Repositorios").
- Al leer y guardar notas, la descripción pasa por `UtilUpdateResourceInDescriptionForRead`/`ForWrite`
  (`Service`), y al guardar se ajustan el `ContentType` y los saltos de línea (ver el punto siguiente). Está
  marcado como *hack* de compatibilidad con `ClientWin`: si lo cambias, comprueba que una nota
  editada en la Web se sigue viendo bien en el escritorio y viceversa.
- **`ContentType` y saltos de línea al guardar una nota desde la Web** (`NotesController.Post`): el
  `ContentType` es el JSON de `ClientWin` (`ContentTypeExt`: vista de la descripción `des` = `markdown`,
  `navigation` o `html`; lenguaje del script `scr`; contenido bloqueado `blk`). Se lee con `GetContentTypeExt`
  (que también lee el formato antiguo de texto plano, `markdown`, `navigation#`...) y se guarda siempre con
  `SetContentTypeExt`, en JSON. Solo se decide la vista: `html` si la descripción empieza por `<BODY`; si no,
  Markdown, conservando `navigation` (vista renderizada en `ClientWin`) o `markdown`; `scr` y `blk` se respetan.
  Los saltos de línea de la descripción se normalizan a un CR LF cada uno (`\r*\n|\r`), como los escribe
  `ClientWin`: un `Replace("\n", "\r\n")` anterior convertía los CR LF en CR CR LF.
- **Descripción de las tareas** (`api/notes/{id}/tasks`, `POST/PUT api/notes/tasks`, y las del calendario): es
  Markdown como la de una nota, así que pasa por `UtilUpdateResourceInDescriptionForRead`/`ForWrite` y al guardar
  sus saltos de línea se normalizan a CR LF.
- **Alarmas de una nota** (sus `KMessage`, pestaña "Alarms" del editor de la Web): se guardan al momento, como las
  tareas. `GET api/notes/{id}/alarms` (la lista, con el nombre del usuario) y `GET api/notes/alarms/{id}`: cualquier
  usuario autenticado; `GET api/notes/{id}/alarms/new` (una alarma nueva con los valores de `Notes.NewMessageAsync`:
  usuario actual, activada, ahora al minuto, Application info), `POST/PUT api/notes/alarms` y `DELETE
  api/notes/alarms/{id}`: Staff+, como los comandos. Las reglas, en `KMessageDto.Validate` (fecha obligatoria; "cada N
  minutos" con minutos). Guardar una alarma no recalcula el estado de la nota ("Alarms pending", `InternalTags`): lo hace
  el guardado de la nota, como con las tareas. Tests en `NoteAlarmsInProcessTests`.
- **Miniatura de una foto** (KNote Atlas 4.6b, `GET api/resources/{id}/thumbnail`, cualquiera con sesión): `ResourceContent.GetPhotoFileAsync`
  (nunca de una nota del sistema) reducida con `AiImageReducer` (lado mayor 320) en un `ResourceThumbnailDto`, que la Web dibuja como
  `data:`. La búsqueda de recursos va por `api/semantic/search` con `ResourceKind`.
- **Opciones de la búsqueda por palabras** (KNote Atlas 4.6a, D18): `GET api/notes/search` admite `searchInDescription`,
  `searchInNoteTasks` y `searchInResources` (`NotesSearchParam`, apagadas sin ellas), como la búsqueda de `ClientWin`; el filtro las
  lleva en `NotesFilterDto` (`SearchInNoteTasks`, `SearchInResources`, para su campo `Description`). La condición de los recursos
  no mira los de las notas del sistema: lo pone el `Service` (`ResourcesExcludedNoteTypeIds`). Los informes de una búsqueda llevan
  las mismas opciones (`NotesListReportRequestDto`).
- **Subir un recurso** (KNote Atlas 4.4b, `POST api/notes/{id}/resources/upload`, Staff+): un formulario multipart
  (`file`, `description`, `loadedDescription`, `descriptionByUser`, `order`) que el navegador envía desde el disco, de hasta
  200 MB (`KntConst.MaxLenNoteResourceFile`); `Notes.UploadResourceAsync` lo escribe a la carpeta de recursos sin cargarlo
  entero (o en memoria con `ContentInDB`). Límites: `[RequestSizeLimit]` del endpoint (Kestrel) y **`Server/web.config`**
  (`maxAllowedContentLength`, para IIS; la publicación lo completa con el `aspNetCore` de siempre). El alta antigua en
  base64 (`POST api/notes/resources`) sigue para los ficheros pequeños. El texto leído de un documento: `POST
  api/resources/{id}/read` (Staff+) y `GET api/resources/{id}/text` (cualquier usuario; su comienzo, `MaxViewerLength`).
  El resumen breve de un documento con la IA (4.4c): `POST api/resources/{id}/summarize?replace=` (Staff+, `AiDocumentSummarizer`,
  cualquier modelo de chat); el lote (`POST api/resources/process`) acepta `Documents` además de `Photos`, y (4.5a)
  `ScannedPages`/`OcrPages`: transcribe las páginas escaneadas con `AiPageTranscriber` (un modelo que vea imágenes, como las
  fotos: `options.NeedsImages`). PDFium dibuja las páginas en el `Server` (`IKntDocumentReader.DrawPage`, de `KNote.Ai`): en un
  sistema donde no carga, las páginas dan un error claro y lo demás sigue. Un documento (4.5b): `GET api/resources/{id}/scanned`
  (sus páginas pendientes, `ScannedDocumentDto`; `null` si no hay) y `POST api/resources/{id}/transcribe?page=N` (una página por
  petición, como las fotos; Staff+, `EnforceAuthorization`).
- **Editar un recurso** (`PUT api/notes/resources`, `ResourceInfoDto`): un recurso que ya existe solo cambia su
  descripción y su orden (`KntNotesSaveResourceInfoAsyncCommand` parte del guardado); no hace falta reenviar el
  fichero (`ResourceInfoDto` solo exige `ContentBase64` a un recurso nuevo), y se conservan el fichero y el
  contenido guardado en la BD (`ResourceInfoDto` no dice si lo está).
- **Notas trazadas** (pestaña "Trace notes" del editor de la Web, Staff+ como los comandos): `GET
  api/notes/{id}/tracenotes` da las dos direcciones (`NoteTraceNotesDto`: `TraceNotesFrom`, la nota es `ToId`;
  `TraceNotesTo`, es `FromId`), cada relación como `TraceNoteInfoDto` (el `TraceNoteDto` más la otra nota, número,
  tema y etiquetas, y el nombre del tipo), resueltas con `TraceNoteRows` de `KNote.Reports`, las mismas filas que el
  editor de `ClientWin`. `POST/PUT api/notes/tracenotes` guarda una relación **al momento** (`Guid.Empty` = nueva;
  en `ClientWin` se guardan con la nota) y `DELETE api/notes/tracenotes/{id}` la borra. `Service` rechaza una nota
  trazada consigo misma (validación del DTO, un 400 de `[ApiController]`) y una relación repetida (mismas notas,
  sentido y tipo, también sin tipo: `KntNotesSaveTraceNoteAsyncCommand`). Los tipos: `TraceNoteTypesController`
  (`api/tracenotetypes`, lectura para cualquier usuario autenticado, escritura Admin); un tipo en uso no se borra
  (la clave ajena de la BD, el error vuelve en el `Result`). Tests en `NotesInProcessTests.Execute_TraceNotesCRUD`
  y `TraceNoteTypesInProcessTests`.
- **Ruta de una carpeta**: `GET api/folders/{id}/path` (`Folders.GetPathAsync` de `Service`, la misma que usa
  `ClientWin`), para el editor de notas.
- **HTML de las notas para la Web**: `POST api/notes/html` (cualquier usuario autenticado; cuerpo: el Markdown
  como cadena JSON) devuelve el HTML de una descripción saneado (`Notes.UtilMarkdownToHtml`: Markdig +
  `KntHtmlSanitizer` de `Service`, las mismas reglas que `ClientWin`); `Client` no genera HTML de notas.
  `HomeNotes`, que es anónimo, devuelve las descripciones ya convertidas así (no hay un endpoint anónimo que
  convierta Markdown arbitrario).
- **Informes y exportación** (`ReportsController`, `api/reports`, Staff+ como en `ClientWin`): `POST noteslist`
  (lista apaisada), `POST notesbook` (libro, un capítulo por nota) y `POST noteslistcsv` (CSV) reciben un
  `NotesListReportRequestDto` (carpeta, búsqueda o filtro, el orden de la lista, vista compacta y la cultura del
  usuario) y `GET notes/{id}?culture=` da el detalle de una nota. Devuelven `ReportDto` (la página HTML completa,
  que `Client` muestra e imprime) o `ReportFileDto` (el CSV, con BOM). La lógica está en `KNote.Reports`
  (`WebReports`, los mismos generadores que `ClientWin`): el servidor recarga la lista entera con el orden pedido,
  las imágenes se cargan de la URL de los recursos de este host (`WebReportResources`) y el HTML de las notas
  sale saneado. La cultura solo vale para esa petición (`UseCulture`). El índice del libro no lleva números de
  página (el navegador no los puede calcular). Tests en `Tests/InProcessIntegrationTests/ReportsInProcessTests`.

## Alarmas (`AlarmsController`, `Helpers/KntAlarms`)

Las alarmas que vencen se **consumen** con `Notes.ConsumeDueAlarmsAsync` (las del usuario actual) o
`ConsumeAllUsersDueAlarmsAsync` (las de todos, Admin): cada una se reprograma o se desactiva con una actualización
condicional y la recibe un solo consumidor, aunque consulten a la vez `ClientWin`, el `Server` y varias pestañas (ver
`CLAUDE.md` raíz). Las fechas son la hora local del servidor, como en `ClientWin`.

- **Avisos de la Web** (`api/alarms`, Staff+): `POST check` consume las alarmas *Application info* vencidas del usuario
  y devuelve `AlarmCheckDto`: los avisos ya rellenos (`AlarmNoticeDto`: alarma, nota, número, tema, comentario y fecha)
  y cada cuántos segundos volver a consultar (`Alarms:AppInfoCheckSeconds`, 60; entre 15 y 3600). `POST notices`
  recibe los `KMessageId` que guarda el panel (en el navegador) y devuelve los datos actuales de los que siguen siendo
  avisos del usuario (`Notes.GetAlarmNoticesAsync`): se omiten los borrados o cambiados a otro usuario o tipo. El
  servidor no guarda qué se ha avisado: lo guarda el navegador, como `ClientWin` en la carpeta del usuario. Lo que
  entrega `check` queda en el registro de los trabajos como «Alarm notices» (T51): `KntAddServices` pone en cada servicio el
  `IKntJobHost` del motor (`IKntService.JobHost`), y el comando anota los avisos que consumió esa petición.
- **Alarmas de correo** (`EmailAlarmsJob`, un trabajo periódico de la mesa ligera del motor del `Server`; hasta la T.2a,
  `EmailAlarmsService`): **se encienden y se programan en cada repositorio** (T40, *Background jobs* › *Scheduled* › *Settings ...*, Admin):
  apagadas de serie, cada minuto encendidas. `Alarms:Email:Enabled` e `IntervalSeconds` ya no se leen (si están, un aviso en el log al
  arrancar, `LEGACY(email-alarms-config)`; KNote Local quita su interruptor antiguo de `knote-local.json` al guardar el correo). **Con testigo**: un
  solo `Server` envía las de un repositorio (dos sobre la misma base de datos las enviarían desde dos cuentas). Sin la sección `Email`
  (`Host`, `FromAddress`) espera con su motivo (`IKntJobCondition`: «The email account of this Server is not configured», en KNote Local «of
  this computer ... (This computer › Email)») y deja el testigo a otro `Server`; «Run now» de unas apagadas no envía nada. Encendido,
  en cada vuelta, en su repositorio, consume las alarmas *Email* de todos los usuarios (un servicio sin usuario: el `Server` no exige
  autorización) y envía cada una al correo de su usuario con la cuenta SMTP de la sección `Email` y el mismo correo que
  `ClientWin` (`Service/Core/KntAlarmEmail`: el tema de la nota, el comentario y la descripción). Sin `Email:Host` o
  `Email:FromAddress` no consume nada. Si el SMTP falla, la alarma se guarda como estaba al vencer, para reintentarla
  en la siguiente vuelta; un usuario sin correo es un fallo definitivo que se escribe en el comentario de la alarma
  (`KntAlarmEmail.FailedComment`, como `ClientWin`). Un repositorio o un correo que falla se registra en el log y los
  demás siguen. Si lo enciendes, desactiva "Process Email alarms" en las Opciones de `ClientWin` (si no, los dos
  envían, aunque cada alarma una sola vez: la envía el primero que la consume). `SendDueAlarmsAsync` es una vuelta de todos los
  repositorios, pública para los tests. Una vuelta sin nada que enviar no escribe en el estado del trabajo (T12).
- Tests en `AlarmsInProcessTests` (dos repositorios; las vueltas del servicio las lanza el test),
  `Tests/ServiceTests/AlarmNoticesServiceTests` y, el encendido por repositorio, `JobsInProcessTests`.

## Asistente de IA (`AiAssistantController`, `api/aiassistant`)

Staff, ProjectManager y Admin (como `KNoteAIAssistantCtrl` en `ClientWin` y los comandos de sesiones):

- `GET providers` — los proveedores configurados (`AiProviderInfoDto`: alias, proveedor, modelo, cuál es el
  predefinido), **nunca** su `ApiKey` ni su `Host`.
- `POST chat` (`AiChatRequestDto`: alias del proveedor, turnos anteriores y pregunta) — un turno con streaming
  como **server-sent events** (`TypedResults.ServerSentEvents`): un `AiChatStreamEventDto` por evento, con su
  `Type` como tipo de evento SSE (`AiChatStreamEventTypes`: `delta`, `tool`, `noteCreated`, `completed` con el
  turno y su uso, `error`). El servidor no guarda la conversación: la manda entera el cliente en cada
  pregunta. Lo que falla antes de empezar (pregunta vacía, proveedor desconocido) es un 400 con `Result`, como
  siempre; lo que falla después, un evento `error`. La lógica del turno es la común de `KNote.Ai`
  (`AiChatTurnStreamer`), con las tools que `KNoteAiTools.GetToolsAsync` da para cada petición (dependen del índice y del
  glosario del repositorio de la sesión); su host en el Server (`Ai/ServerAiToolsHost`)
  guarda las notas de `create_task` y `create_note` en la carpeta Home y las anuncia con eventos `noteCreated`. `chat` y
  `POST actions` (lo aceptado en la tarjeta) activan `EnforceAuthorization` en el servicio de la petición: las herramientas
  pasan por los roles de los comandos, como en `ClientWin`. El turno completado lleva sus `Actions`. Cancelar la
  petición (`RequestAborted`) corta la llamada al proveedor. El mensaje de sistema lo monta
  `KNote.Ai/AiAssistantContext` con el servicio de la petición (reglas, instrucciones, perfil y glosario de KNote Atlas,
  ver «Contexto de la IA» en el `CLAUDE.md` raíz), con las preguntas y respuestas de la conversación para el glosario.
- `POST sessions/attachments` y `GET sessions/{noteId}/attachments/{resourceId}/preview` — los archivos de un mensaje: se guardan antes de enviarlo (`POST chat` lleva `SessionNoteId` y `Attachments`) y sus imágenes se ven por esa vista reducida, que comprueba al dueño de la sesión: la URL de un recurso se sirve sin sesión. `GET providers/{alias}/capabilities` dice si el modelo ve imágenes.
- `GET sessions`, `GET sessions/{noteId}`, `POST sessions` — las sesiones del usuario
  (`IKntService.AiSessions`, ver `CLAUDE.md` raíz). El cliente guarda la sesión tras cada respuesta.

## KNote Atlas: contexto de la IA (`AtlasController`, `api/atlas`)

El perfil, el glosario y las instrucciones de las tareas de la página KNote Atlas (`IKntService.AtlasContext`): `GET profile`,
`GET glossary` y `GET tasks` para cualquier usuario; `POST profile`, `POST profile/fill`, `POST glossary` y
`POST tasks/{taskKey}/customize` (crean la nota con su plantilla, o la devuelven si ya existe) para ProjectManager y
Admin; `POST compose` («What the AI receives», `AiComposeRequestDto` con un texto de prueba para el glosario) para
Staff+. Las notas se guardan con la API de notas de siempre: la regla de guardado está en el `Service`, así que un
Staff recibe un 400 con su motivo aunque `api/notes` acepte Staff. Tests en `Tests/InProcessIntegrationTests/AtlasInProcessTests`.

Proveedores: sección `ai.providers` de `appsettings.json`, con los mismos campos que `AiProviderRef` en
`ClientWin` (`alias`, `provider` = `OpenAI`/`Anthropic`/`Ollama`, `model`, `apiKey`, `host` solo para Ollama).
`Ai/AiProvidersCatalog` descarta (y registra en el log) los que no validan; el primero válido es el
predefinido. Las `apiKey` no van en `appsettings.json`: user-secrets (`ai:providers:0:apiKey`, por posición) o,
si están vacías, las variables `OPENAI_API_KEY`/`ANTHROPIC_API_KEY` (`AiChatClientFactory.ResolveApiKey`). Igual
`webSearchApiKey` (solo Ollama chat, la búsqueda en Internet del asistente con ollama.com); `AiProviderInfoDto.SupportsWebSearch`
dice si el proveedor busca, sin la clave. `POST chat` solo añade la búsqueda con `request.WebSearch` y un proveedor que puede. En
KNote Local va en `knote-local.json` (`webSearchApiKey`, cifrada; `RemoveWebSearchApiKey` la quita).
`Ai/IAiChatClientProvider` construye el `IChatClient` (`AiChatClientFactory` de `KNote.Ai`); existe para que los
tests lo sustituyan. Los proveedores con `kind` = `Embeddings` no son del asistente (`AiProvidersCatalog.Default/Find/
GetInfo` solo ven los de chat): son los modelos de embeddings del Server (ver la sección siguiente); `contextWindow` es el
`num_ctx` del chat de Ollama.

## Índice semántico y búsqueda por significado (`SemanticSearchController`, `api/semantic`)

KNote Atlas, etapa 0 (la lógica está en `Service`, ver «Índice semántico» en el `CLAUDE.md` raíz). Todo actúa sobre el
repositorio de la sesión.

- **Modelos de embeddings del Server**: `KntAddAiAssistant` registra un `IKntEmbeddingGenerators` singleton
  (`AiEmbeddingGenerators` de `KNote.Ai` sobre `AiProvidersCatalog.EmbeddingProviders`, leído cada vez: en KNote Local
  cambian al guardar) y `KntAddServices` lo pone en el `IKntService` de cada petición. Sin proveedores de embeddings no hay búsqueda por
  significado (los endpoints responden con un error claro).
- **Endpoints**: `GET models` (los modelos del repositorio, con si esta instalación los tiene) y `POST models` (Admin);
  `GET installation-models` (Admin: los modelos de chat y de embeddings del Server, para el editor); `GET status`;
  `POST index` (Admin: crear / actualizar o, con `rebuild`, rehacer, en segundo plano), `GET index/progress`,
  `POST index/cancel` y `DELETE index?key=` (Admin: borra el índice de otro modelo); `POST search`
  (`SemanticSearchRequestDto`, cualquier usuario, cancelada con la petición) y `GET notes/{id}/similar` (cualquier
  usuario); `GET evaluation`, `POST evaluation/query` y `POST evaluation/report` (ProjectManager y Admin: el
  laboratorio de evaluación, una consulta por petición). `NotesController.Search`/`Filter` no cambian. Los informes
  (`api/reports`) de una lista por significado repiten la búsqueda (`NotesListReportRequestDto.SearchMode`) y llevan la
  columna Similarity.
- **Trabajos de KNote Atlas** (`Helpers/KntAtlasJobs`, `KntAddAtlasJobs`, `BackgroundService` singleton; hasta la 4.3,
  `SemanticIndexJobs`): el índice semántico y «Process pending resources» (etapa 4, `api/resources/process`, Admin, con
  `AiResourceProcessor`). **Desde la T.2a es una fachada del motor** (`KntJobsService`): sus métodos y resultados son los de antes y cada
  trabajo es uno de la mesa `Ai` (`KntDelegateJob` con el `KntAtlasJob` como lo pedido), así que la purga y las alarmas siguen en la mesa
  ligera; con el constructor de los tests (sus `*Runner`) la fachada tiene su propio motor, que arranca y para con ella.
  **Una cola para todo el Server y un trabajo a la vez**, sea del repositorio y del tipo que sea
  (con un solo Ollama, dos a la vez solo compiten por el modelo), y un trabajo por repositorio y tipo, en marcha o en cola (pedir otro devuelve el que hay; los que
  esperan salen «Queued» con su posición). Cada trabajo crea **su propio** `IKntService` del repositorio con el usuario
  que lo pidió (el de la petición se libera al terminarla) y los modelos del Server. El progreso del último trabajo de
  cada repositorio se guarda en memoria; cada usuario ve y cancela solo el del repositorio de su sesión. Un trabajo que
  falla no para la cola. La puesta al día que pide una búsqueda (`IndexRefreshJob`, T.2b) va en la misma mesa `Ai`: espera a que termine el trabajo en marcha. Cada trabajo pasa su progreso al motor (`AtlasJobProgress`, el panel); la puesta al día del índice que la fachada encola sola tras los recursos o un resumen con nota (`EnqueueIndex(..., cause)`) es de KNote (`EnqueueAutomatic`) y su estado dice por qué. `Engine` da el motor de la fachada (el del `Server` o, en los tests, el suyo).
- **KNote Local**: `api/local` guarda `kind` y `contextWindow` de los proveedores y `POST api/local/ai/test` prueba uno
  (`AiProviderTester`; sin clave, con la guardada).
- Tests: `Tests/InProcessIntegrationTests/SemanticIndexInProcessTests`, `KntAtlasJobsTests`, `ResourceContentInProcessTests`,
  `SemanticSearchInProcessTests` (modelos) y `SearchByMeaningInProcessTests` (búsqueda, parecidas, informes y
  evaluación), con un generador falso (`TestServices` de `KNoteWebApplicationFactory`).

## KNote Atlas: resúmenes (`SummaryController`, `api/summaries`)

Etapa 2 (la lógica en `Service` y `KNote.Ai`, ver «Resumir o traducir un documento largo» en el `CLAUDE.md` raíz). Staff+, en el repositorio
de la sesión, con `EnforceAuthorization` como el asistente. El modelo es el proveedor de chat de `ProviderAlias` o, sin él, el
predeterminado del Server.

- `POST documents/estimate` (`DocumentProcessRequestDto` → `DocumentProcessEstimateDto`: páginas, llamadas, contexto, páginas
  escaneadas sin texto y, con el ritmo del modelo, el tiempo; desde la T.3a, `JobsAhead`: los trabajos de la mesa `Ai` delante).
- `POST documents` encola el resumen en `KntAtlasJobs` (tipo `DocumentProcess`; desde la T.3a, **varios por usuario**, T24, uno tras otro
  en la mesa `Ai`: la clave de la cola es repositorio + tipo + dueño, y el dueño de un resumen es el usuario y **la petición entera**,
  `DocumentProcessRules.RunKey`, T27: la misma petición da la ejecución que hay; como mucho `DocumentProcessRules.MaxPerUser` (5) en cola o
  en marcha por usuario y repositorio, T28, y con más, `SummaryTexts.TooMany`; el índice y los recursos siguen con uno por repositorio),
  `GET documents/runs` (las del usuario en ese repositorio: en marcha, en cola y las últimas terminadas, 20 como mucho
  (`KeepFinished`, en memoria), la más nueva primero, T29/T30; cada una con su `JobId` y, en cola, su `QueuePosition`) y
  `POST documents/cancel/{jobId}` (una suya; `false` si no es suya o ya terminó). Cada pantalla sigue la última de su documento y tipo
  (`DocumentProcessRules.ForDocument`) o del periodo (`ForPeriod`). Al terminar con una nota (también una traducción cancelada, que guarda
  lo traducido), si el repositorio tiene índice, encola su puesta al día.
- Resumir o traducir lo dice `DocumentProcessRequestDto.Kind` (2.1b), en las mismas rutas; `ContinueNoteId` sigue una traducción.
  `GET documents/{resourceId}/translations` da las traducciones de un documento, la última primero, terminadas o no («Continue»).
- **Desde el asistente** (2.1b2b, `process_document`): `AiAssistantController` crea `ServerAiToolsHost` con `KntAtlasJobs`,
  `AiProvidersCatalog`, `KntRepositories` y el usuario de la petición; aceptada la tarjeta (`POST api/aiassistant/actions`), el host
  encola el mismo trabajo para ese usuario en el repositorio de su sesión, con el modelo de `SummaryController` sin alias (el LLM
  recomendado del repositorio o el predeterminado). Detrás de otros trabajos queda en cola: la tarjeta dice cuántos hay delante
  (`IKNoteAiToolsHost.AiJobsAhead`) y al modelo se le dice su puesto; con 5 suyos, `SummaryTexts.TooMany`.
- **Política de ruido** (2.2): `GET noise-policy` y `POST noise-policy/count` (el recuento de una política sin guardar), para cualquier
  usuario con sesión (`[Authorize]` de la clase); `POST noise-policy` la guarda, `[Authorize(Roles = "ProjectManager, Admin")]`, y
  devuelve lo que se guardó (sin los ids que no existen ni los de KNote).
- **Selección** (2.3): `POST selection` (`NoteSelectionRequestDto` → `NoteSelectionResultDto`, sin IA, cancelada si se cierra la petición) y
  `POST relevance/corrections` (los cambios de «Review selection», guardados en «Note relevance»), Staff+, con `EnforceAuthorization`.
- **El resumen de un periodo** (2.5): las mismas rutas de los documentos (`documents/estimate`, `documents`, `documents/runs`,
  `documents/cancel/{jobId}`) con `Kind = PeriodSummary` y `Period` (sin documento); el trabajo es el mismo `DocumentProcess` de la cola, con el
  asunto como `FileName` del progreso.
- **Las dudosas con IA** (2.4): `POST selection/classify` (`NoteClassificationRequestDto`: hasta 10 notas y el alias del modelo; sin él, el
  LLM recomendado del repositorio o el predeterminado, como los documentos) hace un lote con `AiNoteClassifier` y devuelve las respuestas
  guardadas; el cliente pide los lotes uno a uno. Staff+, con `EnforceAuthorization`, cancelado con la petición.

## Chat room (`Hubs/ChatHub`, `ChatRoomController`)

El contrato (rutas, métodos y eventos) está en `Model/Dto/ChatRoomHubContract`, compartido con `Client` y `ClientWin`.
Los hilos los guarda `IKntService.ChatRooms` (ver `CLAUDE.md` raíz).

- **`ChatHub`** (`/chathub`, `[Authorize(Roles = "Staff, ProjectManager, Admin")]`): capa fina sobre
  `IKntService.ChatRooms`. Métodos `GetThreads`, `CreateThread`, `GetGeneralThread`, `Subscribe`, `Unsubscribe` y
  `SendMessage`, que devuelven `Result<T>` (un error es un `Result` inválido, nunca una excepción al cliente).
  **Cada repositorio tiene su chat room**: una conexión está en el repositorio de su token, y el hub crea su servicio
  con `KntRepositories` y `Context.User` (no con el `IKntService` de DI ni con `IHttpContextAccessor`).
  Eventos: `MessageReceived` (al grupo del hilo), `ThreadCreated` y `ThreadActivity` (al grupo del repositorio,
  `repository:{id}`, al que se une cada conexión en `OnConnectedAsync`) y `OnlineUsersChanged` (al grupo del hilo).
  **Un grupo de SignalR por hilo** (`chatroom:{repositorio}:{hilo}`): un cliente recibe los mensajes de los hilos a los
  que se suscribe en su conexión, y se suscribe de nuevo al reconectar (los grupos son de la conexión). Escribir no
  exige suscripción.
- **`ChatRoomManager`** (singleton; un `Hub` vive una llamada): qué hilos sigue cada conexión (los usuarios
  conectados de cada hilo, `OnDisconnectedAsync` los limpia), **un bloqueo por hilo** para guardar y difundir los
  mensajes en orden (el servicio no serializa: añadir un mensaje reescribe la nota) y otro por repositorio para no
  crear dos veces el hilo `General`. Las claves llevan el repositorio (`ChatThreadKey`).
- **Imágenes**: no van por el hub (los mensajes de SignalR son pequeños). `POST api/chatroom/threads/{id}/images`
  (`ChatRoomController`, Staff+, cuerpo `ChatRoomImageDto` en base64) las guarda como recursos de la nota del hilo
  (`ChatRooms.AddImageAsync`) y devuelve su URL y su Markdown con la URL absoluta; el cliente envía ese Markdown
  como un mensaje. En la nota se guarda la ruta relativa a los recursos, como en las descripciones: el hub aplica
  `UtilUpdateResourceInDescriptionForWrite` al guardar y `ForRead` al dar los mensajes (`SendMessage`,
  `Subscribe`), con los `ResourcesContainerRootPath`/`RootUrl` del host si están vacíos, como en las demás peticiones
  (la URL, de la petición de la conexión). Con `MountResourceContainerOnStartup` la URL de los recursos puede ser
  relativa (`/Ruta`): la Web la resuelve sola y ClientWin con un `<base href>` del servidor.

## Historial de las notas (`HistoryController`, `api/history`)

La pestaña «History» del editor de la Web (H.3, ver «Historial de las notas» en el `CLAUDE.md` raíz), para cualquier usuario con sesión
(los comandos son Guest): `GET notes/{noteId}?skip=` (una página de sus filas, `NoteHistoryPageDto`) y `GET notes/{noteId}/versions/{klogId}`
(la nota tal como quedó tras ese cambio, `NoteVersionViewDto`; su descripción pasa por `UtilUpdateResourceInDescriptionForRead`, como al
leer una nota). Desde la H.4a: `GET notes/{noteId}/compare/{klogId}?withCurrentNote=` (Guest, `NoteComparisonDto`; el texto como se guarda,
sin `UtilUpdateResourceInDescriptionForRead`: no se dibuja) y `POST notes/{noteId}/versions/{klogId}/restore` (`Admin, Staff, ProjectManager`,
`NoteRestoreResultDto`; la Web vuelve a leer la nota). Desde la H.4b: `GET deleted` y `POST deleted/{noteId}/recover` («Recover deleted notes»,
`Admin, Staff, ProjectManager`), `DELETE deleted/{noteId}` («Remove permanently», `Admin`), `GET retention` (con sesión) y `PUT retention`
(`Admin`). Desde la H.5a: `POST changes` y `POST changes/users` («Repository changes», con sesión; la consulta en el cuerpo,
`RepositoryChangesQueryDto`): **la estructura la deja fuera el propio comando** para quien no es ProjectManager o superior, porque el
`Server` no aplica los roles de los comandos. Las filas de los trabajos (T.3c) salen ahí para cualquier usuario. Tests en `Tests/InProcessIntegrationTests/HistoryInProcessTests`.

## Calendario de alarmas y panel de tareas (`NotesController`)

Dos lecturas para la Web, de cualquier usuario con sesión (Guest+, como las tareas y alarmas de una nota):
`POST api/notes/alarms/calendar` (`AlarmsCalendarFilterDto` → `AlarmsCalendarDto`: las alarmas del rango y sus
ocurrencias, como mucho `KntConst.MaxAlarmsCalendarOccurrences`, con `Truncated`) y `POST api/notes/tasks/panel`
(`TasksPanelFilterDto` → `TasksPanelDto`; las descripciones de las tareas pasan por
`UtilUpdateResourceInDescriptionForRead`, como las de una nota). Las fechas de las alarmas son la hora del servidor; el
"hoy" del panel de tareas lo manda el navegador (`Today`). La lógica está en `Service` y `Model` (ver `CLAUDE.md` raíz).

## Otros endpoints

- `SystemValuesController`: solo Admin. `WeatherForecastController`: restos de la plantilla.
- `Helpers/CheckUserPermissionsMiddleware`, `HttpContextExtensions` (cabeceras de paginación): sin uso
  actualmente.

## KNote Local (`Server/Local`, `appsettings.Local.json`)

El mismo `Server` y la misma app WebAssembly en `127.0.0.1`, en el equipo del usuario, sin internet (guía de usuario:
`Docs/KNoteLocal.md`). Lo arranca `KNote.Launcher` (ver `Launcher/CLAUDE.md`). **El modo local es la configuración, nunca
un `if` en controladores o páginas**: está activo cuando hay **carpeta de datos** (`KntLocalData.FromEnvironment`:
`Local__DataPath`, que pone el lanzador, o sin ella la predeterminada en el entorno `Local`); sin ella no se registra
nada de lo que sigue y el modo servidor no cambia.

- **Entorno `Local`** (`appsettings.Local.json`): Kestrel solo en `http://127.0.0.1:5280` (`Kestrel:Endpoints`, el
  puerto real lo pone el JSON del usuario), `AllowedHosts` = `localhost;127.0.0.1` (sin él, una web que haga resolver su
  dominio a `127.0.0.1`, *DNS rebinding*, podría leer las respuestas), sin HTTPS ni HSTS, CORS vacío, sin message broker,
  `PasswordReset:PublicBaseUrl` vacío y `ServeRepositoryResources`. `UseStaticWebAssets` en local, para que una
  compilación (F5) sirva la app como en `Development`.
- **Carpeta de datos** (`KntLocalData`; Windows `%LocalAppData%\KNote\Server`, macOS `~/Library/Application
  Support/KNote/Server`, Linux `~/.local/share/KNote/Server`): `knote-local.json` (la configuración del usuario, por
  encima de la demás, recargada al cambiar), `Data` (SQLite), `Resources` (una carpeta por repositorio), `Keys`, `Logs`
  (NLog vía el `gdc` `logDir`, puesto por `Program` antes del primer log) y, mientras corre, `knote-server.pid` y
  `knote-server.token`. **Primer arranque** (`EnsureCreated`): un `InstanceId`, el puerto 5280 o el siguiente libre, un
  `AppSettings:Secret` aleatorio cifrado (nunca uno distribuido) y un repositorio SQLite (`Data/KNote.db`, su base de datos
  la crea `KntSchemaUpdater` al abrirse; el primero que se registra es Admin, la regla de siempre). La escritura es
  atómica (fichero temporal y `File.Move`).
- **Secretos** (`KntSecretProtector`, `KntProtectedJsonConfigurationSource`): valores `protected:...` cifrados con Data
  Protection (`DataProtectionProvider.Create` con `Keys/` y `SetApplicationName("KNote")`, así sobreviven a reinstalar;
  en Windows **`ProtectKeysWithDpapi` explícito**: con una carpeta de claves propia Data Protection no lo hace solo; en
  macOS y Linux, solo los permisos del perfil). Se descifran al leer la configuración; uno que no se puede descifrar
  (claves de otro usuario o equipo) queda vacío y se registra en el log. Se cifran el `Secret`, las claves de IA, la
  contraseña SMTP y las cadenas de conexión de SQL Server.
- **`/health`** (`/KNote/health`, anónimo): `{ app: "KNote", version, instanceId, status }`, para que el lanzador
  distinga su KNote de otro programa o del KNote de otro usuario en el mismo puerto. **`POST /local/stop`** con el token
  de control de la carpeta de datos en `X-KNote-Control` (y desde el propio equipo): para limpio (`StopApplication`);
  lo usan `--stop` del lanzador, el instalador y las actualizaciones (`KntLocalInstance` escribe y borra el PID y el
  token).
- **Capacidades** (`ServerController`, `GET api/server/capabilities`, anónimo, en los dos modos):
  `ServerCapabilitiesDto.LocalAdmin`, para que la Web muestre la pestaña "This computer".
- **API del equipo** (`LocalController`, `api/local`; `KntLocalSettings`): repositorios (añadir SQLite nuevo, SQLite
  existente o SQL Server; renombrar en su BD con `SaveRepositoryNameAsync`; predeterminado; desvincular, nunca el último
  ni el de la sesión, nunca borra la BD), proveedores de IA (la lista entera, la clave nunca se devuelve y vacía la
  conserva), correo (la cuenta SMTP: las alarmas se encienden en cada repositorio, T40), puerto (tras reiniciar), «Background work on this computer»
  (`PUT server/background-work`, `Jobs:AutomaticWork` en `knote-local.json`, al momento; T.3b, T36) y `stop`. **Admin de la sesión y solo
  desde el propio equipo** (`KntLocalOnly`, filtro de recursos: 404 fuera del modo local, 403 desde la red): son del
  equipo, no de un repositorio, y así quedan a salvo si algún día se abre el servidor a la intranet. Un repositorio
  nuevo se abre antes de escribirlo (rechazado si ya está vinculado) y, si al recargar queda fuera, se deshace.
- **Cambios al momento** (`KntLocalSettings.ApplyAsync`): `IConfigurationRoot.Reload()`, `AiProvidersCatalog.Reload()` y
  `KntRepositories.ReloadAsync`. En local `KntAddLocal` sustituye `IOptions<T>` de `AiConfig`, `EmailConfig`,
  `AlarmsConfig` y `PasswordResetConfig` por `KntCurrentOptions` (leen la configuración cada vez); en modo servidor
  siguen los `IOptions` de siempre. Los proveedores de IA del equipo van en **`Local:ai`**, no en `ai`: las listas de la
  configuración se mezclan por posición y asomarían los ejemplos de `appsettings.json`.
- **Repositorios sin reiniciar** (`KntRepositories.ReloadAsync`): una instantánea inmutable que se sustituye entera,
  con las reglas del arranque; si no abre ninguno se conservan los actuales; un token de un repositorio desvinculado da
  401. **Recursos por repositorio** (`AppSettings:ServeRepositoryResources`, en local): un repositorio sin
  `ResourcesContainerRootUrl` la recibe como `/KNote/Resources/{RepositoryId}` y `MapKntRepositoryResources` sirve sus
  ficheros buscando el repositorio en cada petición (nada fuera de su carpeta).
- Tests: `KntLocalDataTests`, `LocalModeInProcessTests` (y su parada y el modo servidor), `LocalSettingsInProcessTests`,
  `KntRepositoriesTests` (recarga y recursos). `KNoteWebApplicationFactory(localDataPath: ...)` arranca en el entorno
  `Local` con esa carpeta (y limpia la variable y el `gdc` al terminar).
- **Probar a mano**: nunca con `ASPNETCORE_ENVIRONMENT=Development`, que carga los user-secrets (con su lista
  `Repositories`, que manda sobre las variables `RepositoryRef__*`). En local: `ASPNETCORE_ENVIRONMENT=Local` y
  `Local__DataPath` con una carpeta de pruebas, o el lanzador con `--data`.

## Configuración y secretos

`appsettings.json` solo contiene marcadores (`"... MyLongStringSecurityKeySecret ..."`). Los valores reales
(`AppSettings:Secret`, `RepositoryRef:ConnectionString` o `Repositories:n:ConnectionString`, `ai:providers:n:apiKey`,
`Email:Password`...) van en user-secrets (`UserSecretsId` en `KNote.Server.csproj`) o variables de entorno
(`RepositoryRef__Orm`, `Repositories__0__Orm`, ...).
No escribas secretos reales en `appsettings.json`.

## Compilar, ejecutar y depurar

- Visual Studio: proyecto de inicio `Server`, perfil `KNote.Server` (`https://localhost:44339/KNote`, abre el
  navegador; permite depurar también `Client`). Hay también un perfil `IIS Express`.
- KNote Local: perfil `KNote.Server (Local)` (VS) y configuración `KNote.Server (Local)` (VS Code), con el entorno
  `Local` y la carpeta de datos predeterminada del usuario; o el lanzador (`Launcher/CLAUDE.md`).
- VS Code: configuración `KNote.Web (Server + Client WASM)` de `.vscode/launch.json` para depurar `Server` y
  `Client` juntos (ver `Client/CLAUDE.md`), o `KNote.Server` (`coreclr`, tarea previa `build: Server`; abre
  `<url>/KNote`) para depurar solo `Server`. La tarea `watch: Server` para iterar sin depurador.- CLI: `dotnet run --project Server/KNote.Server.csproj`.
- `KNote.http`/`KNoteServer.http`: peticiones de prueba manuales.

## Tests

En `Tests/` (`KNoteTest.slnx`), ver `CLAUDE.md` raíz:

- `Tests/InProcessIntegrationTests` — levantan `Server` en proceso con `Tests/Helpers/KNoteWebApplicationFactory`
  (Sqlite temporal por instancia, configuración por variables de entorno `RepositoryRef__*`; con
  `repositoryCount: 2`, `Repositories__0__*`/`Repositories__1__*`, cada variante borra las de la otra, y
  `CreateServiceForRepository(i)` da un servicio directo sobre la base de datos de cada uno, p. ej. para crear los
  usuarios del segundo). Es donde se añaden los tests de un endpoint nuevo. Antes de crear el cliente, `KNoteWebApplicationFactory.AppConfiguration`
  sobrescribe configuración leída con `IOptions` (p. ej. `ai:providers`) y `TestServices` sustituye servicios
  (ver `InProcessTestHost.CreateAuthenticatedClientAsync(configure)`). `AiAssistantInProcessTests` usa
  `Helpers/ScriptedAiChatClientProvider`: un modelo con respuestas guionizadas (texto, uso, llamadas a tools)
  envuelto con las tools y la invocación de funciones reales, sin llamar a ningún proveedor.
  `ChatRoomHubInProcessTests` usa el cliente de SignalR contra el host (`HttpMessageHandlerFactory` del
  `TestServer`, LongPolling) con usuarios Staff y Guest creados por la API. `PasswordResetInProcessTests` cambia
  `IEmailSender` por `Helpers/FakeEmailSender` (guarda los correos; `WaitForAsync`, porque se envían en segundo plano);
  los límites se prueban con un host por test (`PasswordResetRestrictionsInProcessTests`), ya que cuentan todas las
  peticiones de un host. La fábrica guarda los recursos de las
  notas en una carpeta temporal propia (`ResourcesFolder`, `ResourcesContainer`, `ResourcesRootUrl`): sin ella se
  escribirían en el `wwwroot` del proyecto `Server`.
- `Tests/WebApiIntegrationTests` — contra un `Server` real ya en ejecución.

## Añadir un endpoint

1. La operación existe en `Service` (si no, añádela allí, con su `[KntAuthorize]` y su fila en
   `Tests/ServiceTests/CommandAuthorizationMatrixTests`).
2. Acción en el controlador con la plantilla de arriba y su `[Authorize(Roles = ...)]` alineado con el comando.
3. Test en `Tests/InProcessIntegrationTests`.
4. Método en el `I*WebApiService` correspondiente de `Client` (ver `Client/CLAUDE.md`).
