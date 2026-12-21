# CLAUDE.md

Guía de `Client`, el frontend Blazor WebAssembly de KNote. Lee antes el `CLAUDE.md` raíz; la API está en `Server/CLAUDE.md`. El
detalle de la UI está en `Docs/Dev/Web-UI.md` y el de cada funcionalidad en `Docs/Dev/` (secciones «En la Web»).

## Arquitectura

La Web son dos proyectos: `Client` (la UI, en el navegador) y `Server` (API REST + hubs, y hospeda `Client`). Sigue **el mismo diseño
que `ClientWin`**: la lógica de negocio está en `Service` y en los SmartDTO (`Model/Dto`); `Client` **no referencia** `Service` ni
`Repository` (solo `Model`) y llega a `Service` por HTTP.

```
Página (Pages/Notes/NoteEdit.razor) → IStore.Notes (NoteWebApiService, devuelve Result<T>)
  → HTTP api/notes (JWT) → NotesController → IKntService.Notes → comando → IKntRepository
```

| `ClientWin` | `Client` |
|---|---|
| `Core/Store` | `AppStoreService/IStore` + `Store` (`Scoped`: uno por pestaña) |
| `IKntService.Notes`… | `IStore.Notes`… (`I*WebApiService`) |
| `Store.Events` | `AppState.OnChange` / `OnNotifyError` / `OnNotifySuccess` |
| `Ctrl` del caso de uso | Página enrutable (`XxxEdit`, `XxxNew`, `XxxIndex`) |
| `IView*` + `Form` | Componente de presentación (`XxxForm`) con `[Parameter]` y `EventCallback` |

**Las reglas de negocio no van en las páginas**: lo que no es presentación (qué se puede guardar, valores por defecto, permisos finos)
va en `Service` (expuesto por `Server`) o en las validaciones del DTO, para que las dos apps se comporten igual.

Carpetas: `Program.cs` (DI), `App.razor` (router), `AppStoreService/` (`IStore`/`Store`, `AppState`, `ChatRoomHub`, `JobsHubClient`,
`AlarmNotices`, `KntWindows`, `KntSingleFlight`, `KntLatestRequest`, `KntJobWatch`, `ClientDataServices/`), `Auth/`, `Pages/<Área>/`,
`Shared/` (layouts y componentes `Knt*`), `Helpers/`, `wwwroot/` (`css/app.css`, `css/knt-theme.css`, `js/`, `lib/mermaid/`).

## Acceso a datos

- Las páginas usan `@inject IStore store`, **nunca `HttpClient`**. Cada `XxxWebApiService` hereda de `BaseService` y sigue la
  nomenclatura de `Service`. **Todas las peticiones pasan por `BaseService.SendAsync`**, que nunca lanza: sin respuesta, un `Result` no
  válido ya notificado; cancelada por quien llama, un `Result` no válido sin notificar. Todos los métodos aceptan un
  `CancellationToken cancellationToken = default` como último parámetro. `timeout` opcional (las listas, `ListReadTimeout`, 60 s).
- **Contrato de errores**: `Server` devuelve siempre un `Result<T>` (también en los 400) y `BaseService` notifica el error. **Una página
  no vuelve a notificar el error de `store.Xxx`**: basta con `if (result.IsValid)`, y `Entity` solo se usa dentro de él (un `Result` no
  válido puede ser una cancelación). Escrituras con `emitNotifySucess: true`; **un aviso por acción** (si la página avisa con su texto,
  el servicio no pide el genérico). Avisos de 6 s (éxito) y 12 s (error), `Shared/KntNotifications`. Con `notifyErrors: false`, sin
  avisos: para lo que la app pide sola cada cierto tiempo.
- Un 401 con sesión no se notifica: avisa a `AppState.OnSessionEnded`. **En `AppState` solo se cachea una lectura válida.**

## Peticiones: doble envío y cancelación

Blazor vuelve a ejecutar un manejador si el usuario pulsa otra vez mientras espera, y no cancela nada al cambiar de página. Reglas:

- **Escrituras, una a la vez, con `KntSingleFlight`** (`private Task OnSave() => saving.RunAsync(SaveAsync);`); su `IsBusy` llega a los
  botones (`Saving`/`Busy` en los formularios). **Las escrituras no se cancelan nunca** (el servidor puede haberlas aplicado).
- **Diálogos**: `DialogService.Close` cierra el de arriba, sea cual sea: un `Close` tardío cerraría otro. Los `XxxNew`/`XxxEdit` llevan
  `closed = true` en `Dispose` y cierran con `CloseDialog(...)`; `OnExit` no hace nada mientras se guarda. Referencia: `Types/TypeEdit`.
- **Lecturas: gana la última y nada sigue al salir**. Con `KntLatestRequest` (`if (r.Canceled) return;`, su `Dispose` cancela) cuando
  una petición nueva deja vieja a la anterior; con un `CancellationTokenSource` cancelado en `Dispose` para las que solo se paran al
  salir (y sin tocar el estado compartido si se canceló). Si la respuesta modifica un DTO en edición, se lee aparte y se aplica de una vez.
- **Módulos JS** con `js.ImportModuleAsync("./js/xxx.js", store.AppState)`, no con `InvokeAsync("import", ...)`: si el servidor no
  responde avisa y devuelve `null`; el componente sigue sin él y lo vuelve a pedir (`??=`).

## Sesión y roles

- Una sesión está en un repositorio (`knt_repo`); **cambiar de repositorio es volver a entrar** (nunca sin comprobar las credenciales).
  Cada ventana tiene su token; una ventana de la app de otro repositorio sigue con el suyo. Detalle: `Docs/Dev/Autorizacion-y-cuentas.md`.
- **Acciones según el rol** (como `ClientWin`): botones y menús **siempre habilitados**; la acción comprueba el rol al elegirla con
  `Auth/KntAccess` (`Check`/`CheckAsync`) y avisa «Access denied». `KntAccess.HasRole` es la comprobación jerárquica: úsala en vez de
  varios `IsInRole`. Lo que no es una acción elegida se adapta sin avisar.
- Páginas con `@attribute [Authorize(Roles = "...")]` y menú con `<AuthorizeView Roles="...">`: **los roles de ASP.NET no son
  jerárquicos** (enumera todos: `"Staff, ProjectManager, Admin"`). Esto solo decide qué se muestra; **la autorización real está en
  `Server`**: mantén los roles alineados con los de los endpoints.
- **Un componente enrutable usado dentro de una ventana no aplica su `[Authorize]`**: la página de la ventana lleva el suyo.
- La UI muestra u oculta lo que depende del servidor por sus **capacidades** (`api/server/capabilities`), nunca con un «modo local»
  propio (ver `Docs/Dev/KNote-Local.md`).

## SmartDTO

Los DTO heredan de `SmartModelDtoBase`: `IsDirty()`/`SetIsDirty(...)`, `IsNew()`, validación con DataAnnotations y
`Validate(...)`/`IsValid()`/`GetErrorMessage()`. Tras cargar o guardar, `SetIsDirty(false)`; antes de guardar, `if (!dto.IsDirty())
return;`; al salir, se pregunta si `IsDirty()`. **Las reglas viven en el DTO**, no en la página. Cambiar `SmartModelDtoBase` o un DTO
cambia también `ClientWin` y el JSON de la API.

## UI: Radzen.Blazor

- **Radzen.Blazor para toda UI nueva o que se modifique** (<https://blazor.radzen.com/>); consulta su documentación antes de usar un
  componente o parámetro que no aparezca en el código. **Sin Bootstrap, Font Awesome ni otras librerías**: no añadas sus clases; para
  maquetar, `RadzenStack`/`RadzenRow`/`RadzenColumn`/`RadzenCard` y las utilidades `rz-*`; CSS aislado con `::deep` para hijos de Radzen.
- **Colores solo con variables del tema** (`--rz-*` y las de `knt-theme.css`): la app debe verse bien con cualquier tema, claro u
  oscuro. Nunca `rz-background-color-base-*` ni `rz-color-base-*` para fondos (no se invierten en oscuro). En oscuro, nada de botones
  `Variant.Outlined` del color principal (parecen deshabilitados).
- **Formularios**: `EditForm` + `<DataAnnotationsValidator />` con controles de Radzen y `<ValidationMessage>`; nada de
  `InputText`/`InputNumber`/`InputSelect` ni `RadzenTemplateForm`. **Etiqueta encima**: `Shared/KntField`; secciones con
  `Shared/KntFormSection`. Un `RadzenDropDown` con buscador lleva `FilterCaseSensitivity.CaseInsensitive`. Carpeta: `Shared/KntFolderPicker`.
- **`Data` de un `RadzenDataGrid`: siempre una lista nueva** cuando cambia (`rows = ....ToList()`), nunca la misma vaciada y rellenada:
  el grid no vuelve a leerla.
- **Árbol de carpetas**: no calcules `Expanded` a partir de la selección (Radzen cierra la rama cuyo valor pasa de `true` a `false`); las
  ramas abiertas van en `FolderDto.Expanded`.
- Listas de página dentro de `Shared/EntityList`, con las acciones en la cabecera y en el clic derecho (`KntActionsMenu`), **sin columna
  de acciones ni botones por fila**; doble clic, la acción principal. Las listas de notas son `Pages/Notes/NotesGrid` (ver `Web-UI.md`).
- **Cabeceras**: `KntIndexHeader Section="KntSections.Xxx"`; **`Shared/KntSections` es la única fuente** de texto, ruta e icono de cada
  sección (menú, pestañas de `Admin`, cabeceras).
- **Diálogos**: `dialogService.OpenAsync<Componente>(título, parámetros, KntDialogs.Framed(KntDialogs.Small()/Medium()/Large()))` con el
  componente dentro de `Shared/KntDialogFrame`; sin altura fija (si hay una lista que crece, se limita esa zona); parámetros como
  `new Dictionary<string, object?>()`.
- **Tooltips** con `tooltipService.Open(...)`, no con `title`.
- **La Web no menciona `ClientWin` en la interfaz.**
- **Textos** (ver `Docs/Dev/Localizacion.md`): en `Resources/WebTexts.resx`, con sus traducciones (`@WebTexts.Clave`), nunca
  literales en las páginas; `[Required]` con `ErrorMessageResourceType = typeof(WebTexts)`. Un componente de Radzen nuevo: sus claves
  en `Resources/RadzenTexts.resx` (para los idiomas que Radzen no trae, `Helpers/RadzenTextsLocalizer`). Los textos de `index.html`
  antes de arrancar, en `js/knt-language.js`. El idioma se aplica en `Program.cs` antes de `RunAsync`; cambiarlo vuelve a abrir la app.

## Páginas y ventanas

- Por área, un trío: `XxxIndex` (lista), `XxxEdit`/`XxxNew` (caso de uso: cargan, guardan, navegan) y `XxxForm` (presentación).
- **Rutas relativas, sin `/` inicial** (`store.NavigateTo("notes/tree")`): la app vive bajo `/KNote/`.
- **Citas `#123`** en `notes/number/{n}`, **nunca `notes/view/{n}`**: con `notes/view/{id:guid}` serían rutas ambiguas y Blazor rompe el
  enrutador de toda la app.
- **Ventanas de la app** (`AppStoreService/KntWindows`, `js/kntWindows.js`): ver, editar y crear notas, el asistente y el chat room se
  abren en su ventana (`KntWindowLayout`). **El navegador solo deja abrirla justo tras un clic o una tecla: ninguna espera delante.** Cada
  ventana es otra instancia de la app (su `AppState`): lo que necesite se le pasa en la URL. Al guardar, `NotifyNoteSavedAsync` avisa a
  las demás (`KntWindows.NoteSaved`); lo que se guarda al momento y no es la nota (tareas, alarmas), con `NotifyNotePartChangedAsync`
  (`NotePartChanged`), nunca con `NoteSaved` (otro editor de la nota diría que cambió). Cerrar con cambios pregunta con `WatchUnsavedChangesAsync`, **sin `NavigationLock`** (preguntaría
  siempre).
- Un componente suscrito a `AppState.OnChange` implementa `IDisposable` y se desuscribe. `Nullable` activado: `[Parameter]
  [EditorRequired] public NoteDto Note { get; set; } = null!;`.

## Markdown y HTML

- Las descripciones se editan con `Shared/KntMarkdownEditor` (un `textarea` con barra y vista previa, `js/kntMarkdownEditor.js`). **No
  `RadzenMarkdownEditor`**: reanaliza todo el Markdown en .NET en cada tecla (con notas grandes, segundos de retraso). **Quien guarde o
  lea la descripción llama antes a `FlushAsync()`**; el `textarea` **no se enlaza con Blazor** (un render movería el cursor y perdería el
  deshacer).
- **El HTML de una nota no se genera en el navegador**: `ViewMarkdown` lo pide saneado a `Server` (`POST api/notes/html`); Home ya lo
  recibe así. **Nunca insertes HTML de usuario con `MarkupString`**, tampoco el tema de una nota (sanear en WebAssembly se descartó: +680
  KB de descarga y segundos con una nota grande). Para contenido sin HTML que cambia a menudo (chat), `DisableHtml="true"`.
- Mermaid: `ViewMarkdown` lo dibuja con `kntMermaid.render` (una sola copia, ver el `CLAUDE.md` raíz).

## Compilar, ejecutar y depurar

`Client` no se ejecuta solo: arranca siempre `Server` (perfil `KNote.Server` en VS; `KNote.Web (Server + Client WASM)` en VS Code, que
depura los dos; `dotnet watch run --project Server/KNote.Server.csproj` para iterar). Blazor WASM no se detiene en los breakpoints de
`Program.cs` ni del `OnInitialized{Async}` de la primera página. **`DisableBuildCompression`** (`KNote.Client.csproj` y `KNote.Server.csproj`, los
dos) no se quita: una compilación incremental dejaba vieja la copia `.gz` de `_framework/dotnet.js` y la app no arrancaba hasta un
Clean; solo en `Client`, la publicación falla (ver `Docs/Dev/Web-UI.md`). No hay tests de
`Client`: su API se prueba en `Tests/`.

## Añadir una funcionalidad a la Web

1. Si hace falta, DTO en `Model/Dto` y operación en `Service`.
2. Endpoint en `Server/Controllers` con su `[Authorize(Roles = ...)]`.
3. Método en el `I*WebApiService` + implementación (de `BaseService`, con `SendAsync` y el `CancellationToken` último); un dominio nuevo,
   su propiedad en `IStore`/`Store`.
4. Páginas y componentes con Radzen en `Pages/<Área>/`, con su `[Authorize(Roles = ...)]` y las reglas de «Peticiones». Una sección nueva
   del menú: su `KntSection`, su entrada en `Shared/MainLayoutNavMenu.razor` dentro del `<AuthorizeView>` y `KntIndexHeader`. Una parte
   nueva de KNote Atlas es otra pestaña de la página `Pages/Atlas/Atlas.razor`.
5. Si cambia algo de cara al usuario, `Docs/Manual.md` y `Docs/Manual_es.md`.
