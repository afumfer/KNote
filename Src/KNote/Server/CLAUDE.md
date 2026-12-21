# CLAUDE.md

Guía de `Server`, el backend ASP.NET Core de la Web. Lee antes el `CLAUDE.md` raíz y `Service/CLAUDE.md`; `Client/CLAUDE.md` es
el frontend que consume esta API. El detalle de cada funcionalidad está en `Docs/Dev/`.

## Papel

Un proceso que expone la **API REST** (`Controllers/`, `api/[controller]`), los hubs SignalR (`/chathub`, `/jobshub`) y **hospeda la
app Blazor `Client`**, todo bajo la base `/KNote` (`app.UsePathBase("/KNote")`, a juego con `<base href="/KNote/">`).

`Server` es, como `ClientWin`, un consumidor de `Service`. **Los controladores son una capa fina**: HTTP ↔ `IKntService` ↔
`Result<T>`, sin reglas de negocio; lo que deba comportarse igual en la Web y en el escritorio va en `Service`.

```
Client (I*WebApiService) ──HTTP/JWT──► XxxController ──► IKntService.Xxx ──► comando ──► IKntRepository
```

## Arranque (`Program.cs`, `Helpers/KntExtensions.cs`)

- `AiConfig` y `AlarmsConfig` se enlazan **al usarse**, no al arrancar: los tests en proceso los sobrescriben.
- Orden de middleware que importa: `UseForwardedHeaders` el **primero** (si está activo: sin él, el límite de inicios de sesión por
  dirección sería uno para todos y las URLs construidas desde la petición llevarían el host del proxy); `UseKntCors` entre
  `UseRouting` y `UseAuthentication`; `UseRateLimiter` tras `UseRouting`.
- JWT bearer (clave simétrica `AppSettings.Secret`, sin issuer/audience, `ClockSkew = 0`). Para los hubs el token se lee también de
  `access_token` (WebSockets y SSE no envían `Authorization`). `OnTokenValidated` rechaza los tokens sin repositorio (`knt_repo`), de
  uno que no está abierto o con una huella de contraseña que ya no vale; **lo comprueba con un servicio del repositorio del token
  creado por el registro, nunca con el `IKntService` de la petición** (aún no hay `HttpContext.User` y quedaría el del repositorio
  por defecto para toda la petición).
- `KntAddJobs` (el motor de trabajos del `Server`, `KntJobsService`) va **antes** de `KntAddAtlasJobs`. Ver
  `Docs/Dev/Trabajos-en-segundo-plano.md`.
- **Raíz de contenido** = carpeta de la aplicación (`AppContext.BaseDirectory`) salvo en `Development`: arrancado por un servicio o el
  lanzador, el directorio de trabajo puede ser otro y la app saldría en blanco.
- **Estáticos de `Client` con `Cache-Control: no-cache`, también `_framework`** (`KntExtensions.KntClientStaticFileOptions`): sus
  URLs no cambian entre versiones y `_framework/dotnet.js` lleva la configuración de arranque con las huellas de los ensamblados; uno
  viejo en la caché impide arrancar. Test en `ClientStaticFilesInProcessTests`.
- **Idioma de cada petición**: `UseKntRequestLanguage` (`UseRequestLocalization` con un proveedor propio: la cookie `KNoteLanguage`
  y, sin ella, `Accept-Language`), **antes de la autenticación**; los hubs, con `KntHubLanguageFilter`. Lo que el `Server` hace solo, en el suyo
  (`Localization:DefaultLanguage`). Por eso sus textos nunca son `const` ni `static readonly`. Ver `Docs/Dev/Localizacion.md`.
- NLog (`nlog.config`, logs en `Log/`, rutas con `/`). `KntConfigureMessageBroker` es experimental (solo el repositorio por defecto).
- `public partial class Program { }` existe para `WebApplicationFactory<Program>` de `Tests`: **no lo quites**.

## Repositorios (`Helpers/KntRepositories`)

Un `Server` sirve uno o varios repositorios; **una sesión está en uno** (claim `knt_repo`, el `RepositoryId`) y los controladores y
las páginas no saben nada de ello.

- **Configuración**: la lista `Repositories` (los campos de `RepositoryRef` más `IsDefault`; `KntRepositoryConfig`) o, si está vacía,
  la sección `RepositoryRef` (un repositorio: IIS y tests). `appsettings.json` lleva `"Repositories": []` para no tapar el
  `RepositoryRef` de los user-secrets.
- **Al arrancar** (`OpenAsync`, vía `KntRepositoryFactory`): se deja fuera, con el error en el log, el que no abre (no se reintenta),
  una copia de otro (mismo `RepositoryId`) y uno cuyos recursos serían los de otro. Sin ninguno, el `Server` no arranca. Los nombres se
  leen de cada BD.
- **Por petición** (`KntAddServices`): el servicio del repositorio del token o, sin usuario, el predeterminado. **Cada petición recibe
  una copia del `RepositoryRef`**, con la carpeta (`wwwroot`) y la URL de los recursos de este host si la configuración no las da: no
  escribas en un `RepositoryRef` compartido. Con varios repositorios, cada uno necesita su `ResourcesContainerRootPath` y `RootUrl` (solo
  uno puede usar el `wwwroot`); en IIS, cada uno con su directorio virtual y la identidad del pool con permisos en su carpeta.
- Un trabajo de fondo crea **su propio** `IKntService` (el de la petición se libera al terminarla).

## Patrón de un controlador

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

    [HttpPost, HttpPut]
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

- **El cuerpo es siempre un `Result<T>`, también en los `BadRequest`**: `Client` lo lee sin mirar el código de estado para mostrar el
  motivo real. Nunca `BadRequest()` vacío, `Problem(...)` ni un string. Excepciones: `UsersController.Login`/`Register` (`UserTokenDto`)
  y `ChangePassword`/`ResetPassword` (`Result<UserTokenDto>`). Y con `[ApiController]`, un DTO que no pasa la validación del modelo
  devuelve `ProblemDetails`, no `Result` (no está desactivado).
- En el `catch`, `ex.ToApiErrorMessage()` (el mensaje de la causa raíz de la `KntServiceException`).
- **`_service.UserIdentityName` en cada controlador**: es la identidad del usuario para `Service`.
- Los valores por defecto de negocio de un DTO nuevo los pone `Service` (`_service.Xxx.NewAsync()`), expuestos con `GET api/xxx/new`
  (como `NotesController.New`), nunca construidos en `Client`.
- Los endpoints que ejecutan herramientas o acciones de la IA (`aiassistant/chat` y `actions`, `summaries`, la selección y sus
  dudosas, el lote de recursos) activan `EnforceAuthorization` en el servicio de la petición.

## Autorización

- En los controladores: `[Authorize]` en la clase y `[Authorize(Roles = "...")]` por acción. La autorización por comando de `Service`
  está **apagada** aquí: estos atributos son el único filtro. **Los roles de ASP.NET no son jerárquicos**: enumera todos los permitidos
  (`Guest`, `Staff`, `ProjectManager`, `Admin`). Alinea el rol de un endpoint con el `[KntAuthorize]` del comando y con el
  `[Authorize]` de la página de `Client`.
- `[AllowAnonymous]` solo en `Login`, `Register`, `ForgotPassword`, `ResetPassword` y lo que muestra la Home pública
  (`NotesController.HomeNotes`, `FoldersController.HomeChildren`, `SystemValuesController.RepositoryName` y `CitationMark`) y
  `ServerController`/`/health`.
  **Lo que se ve ahí es público: no amplíes esa zona sin decidirlo.**
- Tokens, cuentas, «Olvidé mi contraseña» y límites de intentos: `Docs/Dev/Autorizacion-y-cuentas.md`. `PasswordReset:PublicBaseUrl` se
  configura, **nunca sale de la petición** (su `Host` se puede falsear).

## Notas, recursos y descripciones

- **Compatibilidad con `ClientWin`**: al leer y guardar notas y tareas, la descripción pasa por `UtilUpdateResourceInDescriptionForRead`/
  `ForWrite` (rutas de los recursos). Es un *hack*: si lo cambias, comprueba que una nota editada en la Web se ve bien en el escritorio y
  al revés.
- Al guardar desde la Web (`NotesController.Post`), el `ContentType` se lee con `GetContentTypeExt` (también el formato antiguo) y **se
  guarda siempre con `SetContentTypeExt`**, en JSON; los saltos de línea de la descripción (y de las tareas) se normalizan a un CR LF
  cada uno con `\r*\n|\r` (un `Replace("\n", "\r\n")` convertía CR LF en CR CR LF).
- **Subir un recurso** (`POST api/notes/{id}/resources/upload`, multipart en streaming, hasta 200 MB): los límites son
  `[RequestSizeLimit]` del endpoint (Kestrel) **y `Server/web.config`** (`maxAllowedContentLength`, para IIS).
- **`Client` no genera HTML de notas**: `POST api/notes/html` lo da saneado; `HomeNotes` (anónimo) devuelve las descripciones ya
  convertidas y no hay un endpoint anónimo que convierta Markdown arbitrario.
- **Informes** (`ReportsController`): la lógica está en `KNote.Reports` (`WebReports`, los mismos generadores que `ClientWin`); la
  cultura del usuario solo vale para esa petición (`UseCulture`).
- Detalle de recursos, alarmas, notas trazadas y panel de tareas: `Docs/Dev/Notas.md`.

## IA y KNote Atlas

- Proveedores en `ai.providers` (`Ai/AiProvidersCatalog`; el primero válido de chat es el predeterminado). **`GET
  api/aiassistant/providers` nunca da `ApiKey` ni `Host`.** Las claves **nunca en `appsettings.json`**: user-secrets
  (`ai:providers:0:apiKey`) o `OPENAI_API_KEY`/`ANTHROPIC_API_KEY`. `Ai/IAiChatClientProvider` existe para que los tests lo sustituyan.
- El chat es SSE: lo que falla antes de empezar es un 400 con `Result`; lo que falla después, un evento `error`. El servidor no guarda la
  conversación.
- `Helpers/KntAtlasJobs` es la fachada de los trabajos de KNote Atlas sobre el motor. Detalle en `Docs/Dev/Atlas-asistente.md`,
  `Atlas-busqueda.md`, `Atlas-documentos-y-resumenes.md`, `Atlas-conocimiento.md` y `Trabajos-en-segundo-plano.md` (secciones «En el
  `Server`»).

## Hubs

- `ChatHub` (`/chathub`, Staff+): ver `Docs/Dev/Chat-room.md`. Crea su servicio con `KntRepositories` y `Context.User`, **nunca con el
  `IKntService` de DI ni con `IHttpContextAccessor`**.
- `JobsHub` (`/jobshub`, cualquier usuario con sesión, un grupo por repositorio, `JobsHubContract`).

## KNote Local

El mismo `Server` en `127.0.0.1` (`Server/Local`, `appsettings.Local.json`). **El modo local es la configuración, nunca un `if` en
controladores o páginas**: está activo cuando hay carpeta de datos (`Local__DataPath` o el entorno `Local`); sin ella el modo servidor no
cambia. Detalle: `Docs/Dev/KNote-Local.md`.

## Configuración y secretos

`appsettings.json` solo lleva marcadores. Los valores reales (`AppSettings:Secret`, cadenas de conexión, claves de IA,
`Email:Password`…) van en user-secrets (`UserSecretsId` en `KNote.Server.csproj`) o variables de entorno (`RepositoryRef__Orm`,
`Repositories__0__Orm`…). **No escribas secretos reales en `appsettings.json`.**

## Compilar, ejecutar y depurar

- VS: proyecto de inicio `Server`, perfil `KNote.Server` (`https://localhost:44339/KNote`; depura también `Client`); `KNote.Server
  (Local)` para KNote Local.
- VS Code: `KNote.Web (Server + Client WASM)` (los dos), `KNote.Server` (solo el `Server`), tarea `watch: Server`.
- **Probar a mano nunca con `ASPNETCORE_ENVIRONMENT=Development`** (trampa del `CLAUDE.md` raíz): `Local` y `Local__DataPath` con una
  carpeta de pruebas, o el lanzador con `--data`.
- `KNote.http`/`KNoteServer.http`: peticiones de prueba manuales.

## Tests

- **`Tests/InProcessIntegrationTests`**: levantan el `Server` en proceso con `Tests/Helpers/KNoteWebApplicationFactory` (Sqlite temporal
  por instancia, configuración por variables `RepositoryRef__*`; con `repositoryCount: 2`, `Repositories__0__*`/`__1__*`, y
  `CreateServiceForRepository(i)`; con `localDataPath`, el entorno `Local`). **Es donde van los tests de un endpoint nuevo.**
  `AppConfiguration` sobrescribe la configuración leída con `IOptions` y `TestServices` sustituye servicios (modelo de IA guionizado,
  `FakeEmailSender`). La fábrica guarda los recursos en una carpeta temporal propia (sin ella irían al `wwwroot` del `Server`). Los límites
  de peticiones se prueban con un host por test.
- `Tests/WebApiIntegrationTests`: contra un `Server` real en marcha (ver el `CLAUDE.md` raíz).

## Añadir un endpoint

1. La operación existe en `Service` (si no, añádela con su `[KntAuthorize]` y su fila en `CommandAuthorizationMatrixTests`).
2. Acción en el controlador con la plantilla de arriba y su `[Authorize(Roles = ...)]` alineado con el comando.
3. Test en `Tests/InProcessIntegrationTests`.
4. Método en el `I*WebApiService` correspondiente de `Client` (ver `Client/CLAUDE.md`).
