# Chat room

## Servicio (`IKntService.ChatRooms`, `KntChatRoomCommands.cs`, Staff)

- Cada hilo es una nota `@KNoteChatRoom` (`KntConst.ChatRoomTag`) en la carpeta `KNote Chat Room`, creados la primera vez con
  `KntSystemNotes`. Los hilos son públicos para Staff+; quien crea un hilo, escribe en él o le envía una imagen tiene una `NoteTask` que lo
  hace participante (`IsParticipant`, `TaskUserId`).
- La conversación va en `Description` con `Model/Dto/ChatRoomTranscript` (Markdown con un comentario `<!-- knt-chat:message {...} -->` por
  mensaje: id, usuario, fecha); **el usuario de cada mensaje lo pone el servicio**.
- Imágenes: recursos de la nota (`AddImageAsync`: png/jpg/gif/webp, `KntConst.MaxLenResourceFile`), enviadas como un mensaje con su
  Markdown, con la ruta relativa a los recursos como las descripciones.
- El hilo `General` (`GetGeneralAsync`) es el de KntScript.
- **Filtro de los hilos**: `ThreadsFilter` en `KntChatCtrl` y en `ChatRoomHub` (ver «Filtro de la lista» en `Atlas-asistente.md`), con
  `FindThreadsAsync` (método `FindThreads` del hub) para los mensajes: busca en todos los hilos, seguidos o no, y también en quién escribe. Se
  busca de nuevo al llegar un mensaje y al reconectar, y se borra al crear un hilo y al cerrar. Un `Server` anterior no tiene el método:
  `ChatRoomHubContract.IsMissingMethod` lo distingue y solo se filtra por el título, con un aviso junto a la lista.
- **El servicio no ordena las escrituras**: añadir un mensaje lee y reescribe la nota, así que **el que llama las serializa por hilo** (el
  hub del `Server`).
- El contrato del hub (rutas, métodos, eventos) está en `Model/Dto/ChatRoomHubContract`, compartido por `Server`, `Client` y `ClientWin`.

## En el `Server` (`Hubs/ChatHub`, `ChatRoomController`)

- **`ChatHub`** (`/chathub`, `[Authorize(Roles = "Staff, ProjectManager, Admin")]`): capa fina sobre `IKntService.ChatRooms`; sus métodos
  devuelven `Result<T>` (un error es un `Result` inválido, nunca una excepción al cliente). **Cada repositorio tiene su chat room**: una
  conexión está en el repositorio de su token y el hub crea su servicio con `KntRepositories` y `Context.User` (no con el `IKntService`
  de DI ni con `IHttpContextAccessor`).
- Eventos: `MessageReceived` y `OnlineUsersChanged` al grupo del hilo; `ThreadCreated`/`ThreadActivity` al grupo del repositorio
  (`repository:{id}`). **Un grupo por hilo** (`chatroom:{repositorio}:{hilo}`): un cliente recibe los mensajes de los hilos a los que se
  suscribe en su conexión y **se suscribe de nuevo al reconectar** (los grupos son de la conexión). Escribir no exige suscripción.
- **`ChatRoomManager`** (singleton; un `Hub` vive una llamada): qué hilos sigue cada conexión, **un bloqueo por hilo** para guardar y
  difundir en orden, y otro por repositorio para no crear dos veces `General`. Las claves llevan el repositorio (`ChatThreadKey`). Un
  usuario conectado varias veces se cuenta una.
- **Imágenes**: no van por el hub (los mensajes de SignalR son pequeños): `POST api/chatroom/threads/{id}/images` (Staff+, base64) las
  guarda y devuelve su Markdown con la URL absoluta. El hub aplica `UtilUpdateResourceInDescriptionForWrite` al guardar y `ForRead` al
  dar los mensajes. Con `MountResourceContainerOnStartup` la URL puede ser relativa: la Web la resuelve sola y `ClientWin` con un
  `<base href>` del servidor.
- Tests: `InProcessIntegrationTests/ChatRoomHubInProcessTests` (cliente SignalR contra el `TestServer`, LongPolling).

## En la Web (`Pages/ChatRoom`, `AppStoreService/ChatRoomHub`)

- `ChatRoom` es el caso de uso (`ChatRoomThreadsList`/`ChatRoomThreadNew`, presentación); **el estado vive en `store.ChatRoom`**, no en la
  página. `MainLayout` lo conecta al iniciar sesión un Staff+ y lo desconecta al cerrarla; el token es el del `HttpClient`
  (`AccessTokenProvider`) y la reconexión vuelve a suscribir los hilos seguidos (los grupos de SignalR son de la conexión).
- La conversación es un `RadzenChat` **sin `MessagesChanged`** (lo escrito solo aparece cuando lo devuelve el servidor) y con
  `MessageTemplate`, para pintar con `ViewMarkdown DisableHtml="true"` en vez de su `RadzenMarkdown`; su `pre-wrap` se anula en
  `ChatRoom.razor.css`. Baja al final en `OnAfterRenderAsync` y al cargar imágenes (`js/chatRoom.js`).
- Imágenes: pegar o soltar (`js/chatRoom.js` → `[JSInvokable] OnImage`), subida REST con `ChatRoomHub.SendImageAsync`
  (`ChatRoomHubContract.ImagesPath`) y un mensaje con su Markdown.
- **En su ventana** (`ChatRoomWindow`, `chat/window?threadId=`): **`KntWindowLayout` no conecta el hub**; lo conecta la página antes de
  dibujar `ChatRoom` (`StartForUserAsync`, la misma comprobación de rol) y lo desconecta al cerrarse. Cada ventana tiene su conexión y
  `Server` cuenta una sola vez a un usuario conectado varias veces.

## En ClientWin (`KntChatCtrl`, `KntChatForm`)

- El chat room es el del `Server`, no el de un repositorio de `ClientWin`. **`ClientWin` no tiene cuenta en el `Server`**: en Opciones ›
  *Chat room*, `ChatRoomServer.SignInAsync` (`api/users/login`, URL deducida de la del hub con `ChatRoomServer.BaseUrl`) entra en todos los
  repositorios del `Server` donde valen las credenciales y guarda `ChatHubConfig.Repositories` (`RepositoryId`, `Name`, `Token`: **un token
  por repositorio**, secreto DPAPI) y `UserName`; la contraseña no. **Los tokens son del servidor de la URL: cambiarla los olvida**
  (`OptionsEditorForm.ControlsToModel`). Un token de antes del multirepositorio no vale: hay que volver a entrar.
- **Un chat conectado cada vez** (`ChatHubConfig.RepositoryId`, `Current()`): el combo de la ventana llama a
  `KntChatCtrl.SelectRepositoryAsync`, que guarda (`SaveSettings`, sustituido en los tests), deja la otra conexión **sin su manejador
  `Closed`** (para que no se reconecte), olvida sus hilos y conecta con el token del elegido. Son repositorios del `Server`, no los
  enlazados. `ChatHubConfig.UserName` (no `Store.AppUserName`) decide qué mensajes son propios.
- `KntChatCtrl` (Staff, de aplicación) usa `Core/IChatRoomConnection` (`HubConnection` con `AccessTokenProvider` y
  `WithAutomaticReconnect`; `ConnectionFactory` `internal` para los tests), con el comportamiento de la Web. **Los callbacks del hub llegan
  en hilos del pool y se pasan al hilo de UI** (`UiContext`); **llama a la vista solo si existe** (un script no la tiene).
  `KNoteManagementCtrl` lo arranca oculto y muestra la vista con un mensaje de otro usuario. Al arrancar, un fallo deja
  `ChatHubAutoConnectDisabled` y un aviso no bloqueante; un 401/403 es `NotAuthorized`.
- Imágenes: `SendImageAsync` valida y sube con `ChatRoomServer.UploadImageAsync` (REST; `ImageUploader` `internal`); en la conversación el
  soltar está desactivado (`AllowExternalDrop = false`: WebView2 la sustituiría por el fichero). Pegar ficheros: `Utils/KntClipboardFiles`.
- `KntChatForm`: `Views/ChatRoomWebRenderer` + `Core/ChatRoomHtml` (puro, testeado: carga la página del hilo una vez y añade cada mensaje por
  script). La página lleva un `<base href>` del servidor (las URLs de imágenes pueden ser relativas). Ventana en
  `AppUserState.ChatRoomWindow`.
