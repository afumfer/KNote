# KNote Local

El mismo `Server` y la misma app WebAssembly en `127.0.0.1`, en el equipo del usuario, sin internet. Guía de usuario:
`Docs/KNoteLocal.md` (raíz del repositorio). Lo arranca `KNote.Launcher` (ver `Launcher/CLAUDE.md`). **El modo local es la configuración,
nunca un `if` en controladores o páginas**: está activo cuando hay **carpeta de datos** (`KntLocalData.FromEnvironment`: `Local__DataPath`,
que pone el lanzador, o sin ella la predeterminada en el entorno `Local`); sin ella no se registra nada de lo que sigue.

## En el `Server` (`Server/Local`, `appsettings.Local.json`)

- **Entorno `Local`**: Kestrel solo en `http://127.0.0.1:5280` (el puerto real lo pone el JSON del usuario), **`AllowedHosts` =
  `localhost;127.0.0.1`** (sin él, una web que haga resolver su dominio a `127.0.0.1`, *DNS rebinding*, podría leer las respuestas), sin
  HTTPS ni HSTS (`UseHttpsRedirection = false`), CORS vacío, sin message broker, `PasswordReset:PublicBaseUrl` vacío y
  `ServeRepositoryResources`. `UseStaticWebAssets` en local, para que una compilación (F5) sirva la app como en `Development`.
- **Carpeta de datos** (`KntLocalData`; Windows `%LocalAppData%\KNote\Server`, macOS `~/Library/Application Support/KNote/Server`, Linux
  `~/.local/share/KNote/Server`): `knote-local.json` (la configuración del usuario, por encima de la demás, recargada al cambiar), `Data`
  (SQLite), `Resources` (una carpeta por repositorio), `Keys`, `Logs` (NLog vía el `gdc` `logDir`, puesto por `Program` antes del primer
  log) y, mientras corre, `knote-server.pid` y `knote-server.token`.
- **Primer arranque** (`EnsureCreated`): un `InstanceId`, el puerto 5280 o el siguiente libre, un `AppSettings:Secret` **aleatorio y
  cifrado (nunca uno distribuido)** y un repositorio SQLite (`Data/KNote.db`; el primero que se registra es Admin). Escritura atómica
  (temporal y `File.Move`).
- **Secretos** (`KntSecretProtector`, `KntProtectedJsonConfigurationSource`): valores `protected:...` cifrados con Data Protection
  (`Keys/`, `SetApplicationName("KNote")`, sobreviven a reinstalar; **en Windows `ProtectKeysWithDpapi` explícito**: con una carpeta de
  claves propia Data Protection no lo hace solo; en macOS y Linux, solo los permisos del perfil). Uno que no se puede descifrar queda vacío
  y se registra. Se cifran el `Secret`, las claves de IA (también `webSearchApiKey`), la contraseña SMTP y las cadenas de SQL Server.
- **`/health`** (`/KNote/health`, anónimo): `{ app, version, instanceId, status }`, para que el lanzador distinga su KNote de otro programa
  o del de otro usuario. **`POST /local/stop`** con el token de control en `X-KNote-Control`, desde el propio equipo: para limpio
  (`StopApplication`); lo usan `--stop`, el instalador y las actualizaciones (`KntLocalInstance` escribe y borra el PID y el token).
- **Capacidades** (`ServerController`, `GET api/server/capabilities`, anónimo, en los dos modos): `ServerCapabilitiesDto.LocalAdmin`.
- **API del equipo** (`LocalController`, `api/local`, `KntLocalSettings`): repositorios (añadir SQLite nuevo o existente o SQL Server;
  renombrar en su BD; predeterminado; desvincular, nunca el último ni el de la sesión, nunca borra la BD), proveedores de IA (la lista
  entera; la clave nunca se devuelve y vacía se conserva; `POST ai/test`), correo (la cuenta SMTP; las alarmas se encienden en cada
  repositorio), puerto (tras reiniciar), «Background work on this computer» (`PUT server/background-work`, `Jobs:AutomaticWork`) y `stop`.
  **Admin de la sesión y solo desde el propio equipo** (`KntLocalOnly`: 404 fuera del modo local, 403 desde la red). Un repositorio nuevo
  se abre antes de escribirlo (rechazado si ya está vinculado) y, si al recargar queda fuera, se deshace.
- **Cambios al momento** (`KntLocalSettings.ApplyAsync`): `IConfigurationRoot.Reload()`, `AiProvidersCatalog.Reload()` y
  `KntRepositories.ReloadAsync`. En local `KntAddLocal` sustituye los `IOptions<T>` de `AiConfig`, `EmailConfig`, `AlarmsConfig` y
  `PasswordResetConfig` por `KntCurrentOptions` (leen la configuración cada vez). **Los proveedores de IA del equipo van en `Local:ai`, no
  en `ai`**: las listas de la configuración se mezclan por posición y asomarían los ejemplos de `appsettings.json`.
- **Repositorios sin reiniciar** (`KntRepositories.ReloadAsync`): una instantánea inmutable que se sustituye entera; si no abre ninguno se
  conservan los actuales; un token de un repositorio desvinculado da 401. **Recursos por repositorio** (`ServeRepositoryResources`): uno sin
  `ResourcesContainerRootUrl` la recibe como `/KNote/Resources/{RepositoryId}` y `MapKntRepositoryResources` sirve sus ficheros (nada fuera
  de su carpeta).
- **Probar a mano**: nunca con `Development` (los user-secrets mandan); `ASPNETCORE_ENVIRONMENT=Local` y `Local__DataPath` con una carpeta
  de pruebas, o el lanzador con `--data`. VS: perfil `KNote.Server (Local)`; VS Code: configuración `KNote.Server (Local)`.
- Tests: `KntLocalDataTests`, `LocalModeInProcessTests`, `LocalSettingsInProcessTests`, `KntRepositoriesTests`.
  `KNoteWebApplicationFactory(localDataPath: ...)` arranca en el entorno `Local` con esa carpeta y limpia la variable y el `gdc` al terminar.

## En la Web (`Pages/Local`, `IStore.Local`)

- `IStore.Server.GetCapabilitiesAsync` (sin notificar errores): `Admin.razor` añade la pestaña «This computer» (`KntSections.ThisComputer`)
  solo con `LocalAdmin`.
- `LocalSettingsIndex`: cuatro `KntFormSection` que leen y guardan cada una lo suyo: `LocalRepositories` (`LocalRepositoryAdd` según
  `LocalRepositoryKind`, `LocalRepositoryRename`; el servidor devuelve la lista como queda tras cada cambio), `LocalAiProviders` (la lista
  entera se guarda en cada cambio; el primero es el predeterminado; `LocalAiProviderEdit`, la clave nunca vuelve y vacía se conserva; «Context
  size» solo para el chat de Ollama; «Test»), `LocalEmailSettings` y `LocalServerSettings` (incluye «Background work on this computer» y
  «Stop local server»).
- La app es instalable (ver `Web-UI.md`), también en modo servidor.
