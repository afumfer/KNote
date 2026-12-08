# Autorización, usuarios y cuentas

Reglas generales en `Service/CLAUDE.md` («Autorización por comando», «Usuarios y secretos»). Aquí, el detalle.

## Roles

- `EnumRoles` jerárquicos `Guest < Staff < ProjectManager < Admin`, leídos de `User.RoleDefinition` con `KntRoles`. Son **por
  repositorio**.
- Autorización por comando con `[KntAuthorize]`/`[KntAllowAnonymous]`, comprobada por `KntCommandServiceBase.ValidateAuthorizationAsync`
  solo con `EnforceAuthorization` (activo en `ClientWin`, apagado en el `Server`, salvo en los endpoints que ejecutan herramientas o
  acciones de la IA). Matriz: `Tests/ServiceTests/CommandAuthorizationMatrixTests`.
- `ClientWin` añade la autorización de sus casos de uso (`[KntAuthorize]` en los `Ctrl`, ver `ClientWin/CLAUDE.md`). La autorización la
  aplica la aplicación: quien tenga la cadena de conexión de una BD no queda limitado por ella.

## Usuarios

- **Registro** (`Users.RegisterAsync`): el rol del usuario nuevo lo decide el `Service`: Admin mientras haya como mucho un Admin, Guest
  después; nunca el cuerpo de la petición. `CreateAsync` es el alta que hace un Admin, con el rol que elija.
- **Nombre de usuario y correo únicos**: regla del dominio en todos los comandos que guardan un usuario (`KntUserUniqueness`: `SaveAsync`
  del editor del Admin, `CreateAsync`/`RegisterAsync`, `SaveProfileAsync`); devuelve un `Result` no válido que nombra el valor repetido. Los
  índices únicos de la BD siguen como última defensa.
- **Cuenta** (`KntUserCommands.cs`): `GetProfileAsync`/`SaveProfileAsync`/`ChangePasswordAsync` actúan siempre sobre el usuario actual
  (`UserIdentityName`), nunca sobre un id de fuera (Guest; un usuario deshabilitado se rechaza también donde no se comprueba el rol). El
  nombre de usuario no se cambia ahí y un email nuevo pide la contraseña actual.
- **Contraseñas**: toda contraseña nueva (registro, alta, `SetPassword`, cambio, restablecimiento) pasa por `KntPasswordPolicy` (`Model`);
  el hash y su comprobación solo en `Service/Core/KntPasswordHasher`, que da también la huella de la contraseña (`Stamp`, para los tokens
  del `Server`, `GetPasswordStampAsync`).
- **«Olvidé mi contraseña»**: `CreatePasswordResetAsync`/`ResetPasswordAsync`, anónimos, con un token firmado con la clave de quien lo
  emite (`Service/Core/KntPasswordResetToken`: usuario, caducidad, huella y repositorio; sin nada en la BD; sirve una vez porque la huella
  cambia).
- El correo (`Service/Core/EmailSender`: `SmtpSettings`, `IEmailSender`) lo comparten `ClientWin` y `Server`.
- Tests: `Tests/ServiceTests/UserAccountServiceTests`, `UserPasswordResetServiceTests`.

## En el `Server`

- **El token** lo emite `UsersController.BuildTokenAsync` para un repositorio: `Name` (UserName), `UniqueName` (email), `Jti`, `knt_repo`
  (el `RepositoryId`) y un `Role` por cada valor de `User.RoleDefinition` en **ese repositorio**; HS256 con `AppSettings.Secret`; un año.
  Un token sin `knt_repo` (de antes del multirepositorio) se rechaza: tras actualizar, todos vuelven a entrar una vez.
- **Sesiones cerradas al cambiar la contraseña**: el token lleva `knt_pwd`, la huella de la contraseña en su repositorio, y
  `OnTokenValidated` rechaza el que no la lleva o no coincide (API y hubs). `Helpers/KntPasswordStamps` las cachea un minuto por
  repositorio y usuario; lo que cambia la contraseña en el `Server` la olvida al momento; un cambio desde `ClientWin` cuenta en un minuto
  como mucho.
- **Iniciar sesión** (`POST api/users/login`) en dos pasos: sin `RepositoryId`, las credenciales se comprueban en cada repositorio; válidas
  en uno, su token; en varios, `success = false` sin token, con `UserTokenDto.Repositories` (solo donde valen: a un anónimo no se le dice
  qué repositorios hay); el cliente vuelve a enviar las credenciales con el `RepositoryId` elegido. Con `RepositoryId`, solo ahí.
- **Registro** (`Register`, anónimo): en el repositorio por defecto. El alta por un Admin (`POST api/users`), en el de su sesión.
- **Perfil** (`GET/PUT api/users/me`): **solo en el repositorio de la sesión** (el mismo nombre en otro repositorio puede ser otra
  persona, y guardar el perfil no pide la contraseña). **Cambio de contraseña** (`POST api/users/me/password`): primero en el repositorio
  de la sesión (si falla, nada más) y después en los demás donde la contraseña actual abre ese usuario; `UserTokenDto.Notice` dice dónde.
  `PUT api/users/{id}/password`: un Admin pone la de otro, en su repositorio.
- **Olvidé mi contraseña** (`POST api/users/forgot-password`): responde siempre lo mismo y, por cada repositorio donde está el usuario con
  correo, un token (`KntPasswordResetToken` v2, solo vale en su repositorio). Se agrupan por **usuario y correo** (lo que prueba quién pide
  es el buzón) y `KntPasswordResetMail` envía en segundo plano (la respuesta tarda lo mismo) **un correo con un solo enlace** por grupo,
  `{PasswordReset:PublicBaseUrl}reset-password?token=...` (`KntPasswordResetLinkToken`: la lista de tokens, sin firma propia). Sin
  `PublicBaseUrl`, `Email:Host` o `Email:FromAddress` responde que no está disponible. `POST api/users/reset-password` pone la contraseña
  en cada repositorio del enlace; en uno, su token; en varios, `Repositories` y `UserName` (el cliente entra como en el segundo paso).
- **Límites** (`[EnableRateLimiting]`, por IP, ventana fija): `RateLimits:SignInPerMinute` (10) y `PasswordResetPerHour` (10). El 429 se lee
  como `Result<T>` y como `UserTokenDto`. `Register` no está limitado (los tests en proceso registran muchos usuarios).
- Tests: `InProcessIntegrationTests/PasswordResetInProcessTests`, `PasswordResetRestrictionsInProcessTests` (un host por test),
  `MultiRepositoryInProcessTests`.

## En la Web (`Client/Auth`, `Pages/Auth`)

- **Entrar y registrarse**: `Auth/KntSignIn` (`Scoped`, una operación a la vez) abre el diálogo, llama a `IStore.Users` e inicia la sesión; lo
  usan la cabecera (`AdminLogin`) y la tarjeta de acceso. Si las credenciales valen en varios repositorios, la respuesta trae `Repositories` y
  `Auth/ChooseRepository` pide uno; se reenvía el login con su `RepositoryId`. Cambiar de repositorio (`ChangeRepositoryAsync`) es el `Login`
  con el usuario relleno (`ChangingRepository`). Al entrar en otro: `AppState.ClearUserData` (también `HomeFolderId`), `MainLayout` relee el
  nombre del repositorio en cada `AuthenticationStateChanged`, Home relee y `ChatRoomHub` se reconecta (compara usuario y repositorio).
- **Menú del usuario** (`Pages/Auth/AdminLogin`): `UserProfile`, `ChangePassword` (al terminar entra con el token nuevo del servidor y
  muestra su `Notice`), «Change repository», «Sign out». Un Admin pone la contraseña de otro con `Users/UserSetPassword`. `KntPasswordPolicy`
  se comprueba antes de enviar, también al registrarse.
- **Olvidé mi contraseña**: `Auth/ForgotPassword` encima de `Login`; el enlace del correo va a la página anónima `Auth/ResetPassword`
  (`/reset-password?token=`), que entra con el token devuelto o, si se puso en varios repositorios, con `KntSignIn.SignInWithAsync`.
- **Token** (`Auth/AuthenticationProviderJWT`, también `ILoginService`): en memoria y en `sessionStorage` (`KNoteSessionToken`, sobrevive a
  recargar), y la última sesión iniciada en `localStorage` (`TOKENKEY`), con la que empieza una ventana nueva. Lo pone como `Authorization:
  bearer` del `HttpClient` compartido y construye el `ClaimsPrincipal` con los claims del JWT (nombre, roles del repositorio de la sesión,
  `knt_repo`). Los roles se escriben con los nombres de `EnumRoles`.
- **Sesión de cada ventana**: `Login` y `Logout` lo anuncian por el canal `knote-session` (`KntWindows.NotifySessionChangedAsync`/
  `SessionChanged`). Otra pestaña principal (`MainLayout`) adopta la sesión nueva (`AdoptLastSessionAsync`) y, si es de otro repositorio,
  vuelve a Home; **una ventana de la app (`KntWindowLayout`) de otro repositorio sigue con su token** y muestra un aviso fijo, también al
  recargar: así una nota del repositorio A nunca se guarda con el token de B.
- **Sesión rechazada**: el 401 avisa a `AppState.OnSessionEnded` y los layouts llaman a `ILoginService.SessionRefusedAsync`, que adopta el
  token de `localStorage` si otra ventana guardó uno nuevo **del mismo repositorio** (tras cambiar la contraseña) o cierra la sesión de esa
  ventana (`SignOutHereAsync`; el de `localStorage` solo se borra si era el mismo token). Cerrar sesión vacía lo leído con ella
  (`AppState.ClearUserData`: árbol, carpeta, carpeta de Home, filtro, posiciones de las listas).
- **Página sin acceso**: ver «Páginas» en `Web-UI.md` (`KntAccessDenied`, `LayoutOf`). Acciones según el rol: `KntAccess` (`Client/CLAUDE.md`);
  la comprobación es síncrona (el `AuthenticationState` ya resuelto), así que una acción que abre una ventana comprueba sin esperar.

## En ClientWin (`Store.Security`, `Core/KntSecurityContext`)

- Detalle del modelo de dos niveles (atributo en el `Ctrl`, comandos del `Service`): `ClientWin/CLAUDE.md`. `RequiredAuthorization` es
  virtual (`RepositoryEditorCtrl` lo decide por `EditorMode`) y `AuthorizationResource` dice contra qué repositorio se mira el rol (en
  `CtrlEditorBase`, su `Service`; sin repositorio, el rol de aplicación). `IsAuthorized()` comprueba sin avisar (lo que arranca solo).
  `Store.AccessDeniedNotifier` (el `MessageBox`) lo conecta `Program`; es `null` fuera de la app (tests).
- **Roles por repositorio** (clave `IKntService.IdServiceRef`); el de aplicación es el más alto entre los vinculados (Guest como mínimo).
  `KntSecurityContext` guarda el modo de acceso, la contraseña **solo en memoria** y el rol de cada repositorio.
- **Acceso** (`Program.SignInAsync`/`LinkRepositoriesAsync`): con `AuthenticationMode = Credentials`, `LoginCtrl` pide usuario y
  contraseña; cada repositorio pasa por `Store.AuthenticateRepositoryAsync(service)` antes de vincularse (registrado, con la misma contraseña
  si hay credenciales; registro ofrecido con `UserRegisterCtrl`; o no vinculado en esta sesión). Tras gestionar un repositorio,
  `Store.RefreshRepositoryRoleAsync`.
- **Cuenta** (`UserProfileCtrl`, `ChangePasswordCtrl`, `[KntAuthorize(Guest, Application)]`): el usuario existe una vez en cada repositorio;
  el perfil se guarda por defecto en todos y la contraseña cambia en todos (con credenciales, la misma tiene que abrirlos todos);
  `Store.Security.PasswordChanged` la actualiza en la sesión. `Core/RepositoriesOperation<T>` recorre los repositorios y recoge dónde falló
  sin parar en el primero. Sin correo, el login explica quién puede poner una contraseña nueva (`LoginCtrl.ForgotPasswordHelp`).
- La barra de estado pinta los textos de `KNoteManagementCtrl` (`SessionUserInfo`/`SessionUserDetail`). Esta autorización la aplica la app:
  quien tenga la cadena de conexión de una BD no queda limitado por ella.
