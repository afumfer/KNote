# La UI de la Web (`Client`, Radzen.Blazor)

Detalle de `Client/CLAUDE.md`: cómo está montada la UI con Radzen y los patrones de cada pieza. Las reglas que se aplican siempre
están en `Client/CLAUDE.md`. Lo de cada funcionalidad está en su documento (secciones «En la Web»).

## Integración de Radzen

- Paquete `Radzen.Blazor` (la versión, en `KNote.Client.csproj`). Al actualizarlo, lee su changelog.
- Servicios: `builder.Services.AddRadzenComponents()` en `Program.cs` (`DialogService`, `NotificationService`, `TooltipService`,
  `ContextMenuService`…).
- `<RadzenComponents />` solo en los layouts: `Shared/MainLayout` y `Shared/KntWindowLayout`, que tiene el suyo. Sin él, esos servicios no
  muestran nada.
- Parámetros de un diálogo: `new Dictionary<string, object?>()`, la firma de `DialogService.OpenAsync` en Radzen 12.
- Iconos: nombres de Material Symbols (`Icon="save"`).

### Layout

`RadzenLayout` con `RadzenHeader`, `RadzenSidebar` (`RadzenPanelMenu`), `RadzenBody` y `RadzenFooter`; el pie es `Shared/MainLayoutFooter`.
Las ventanas de la app usan `Shared/KntWindowLayout`, que solo tiene `RadzenBody`.

El sidebar:
- Siempre visible, con `Expanded="true"` y `Responsive="false"`. Plegado, Radzen lo deja con ancho 0.
- Su botón cambia el `DisplayStyle` entre `IconAndText` e `Icon` (`MainLayoutNavMenu.Compact`, clase `knt-sidebar-compact`).
- La elección se guarda en `localStorage` (`KNoteMenuCompact`). Sin ella, `RadzenMediaQuery` (768 px como máximo) empieza solo con iconos.

### Tema

- `<RadzenTheme Theme="@KntThemes.Default" />` va en el `<HeadContent>` de `App.razor`, no en un `<link>` fijo, seguido de
  `css/knt-theme.css`.
- Tema, modo y WCAG se eligen en `Shared/KntThemeSelector` y todo pasa por `ThemeService`.
- Se guardan en cookies (`KNoteTheme`, `KNoteThemeWcag`, `KNoteThemeVersion`):
  - `App.razor` las lee de forma síncrona (`kntTheme.read`) antes de pintar `RadzenTheme`;
  - se escriben en `ThemeService.ThemeChanged` (`kntTheme.save`);
  - `js/knt-theme.js`, en el `<head>`, carga la hoja del tema guardado antes de que arranque Blazor, para que no destelle el tema por
    defecto, y la quita cuando carga `#radzen-theme-link`.
- **No uses `CookieThemeService` de Radzen**: no guarda el WCAG.
- La cabecera de Home (`soft`/`ink`) no es de Radzen: la cookie `KNoteHomeHeader` se aplica como atributo `data-knt-home-header` de
  `<html>`, puesto antes de arrancar Blazor.

### Colores

- Colores fijos, solo estos: `--knt-brand` (el ámbar del logo, `Shared/KntLogo` con `currentColor`), `--knt-ink` y `--knt-paper*`.
- Para un fondo suave, `knt-background-subtle`.
- Los estados también salen del tema: `.invalid` y `.validation-message` en `knt-theme.css`, y `--rz-warning-lighter`, `--rz-danger`.
- **Un ajuste solo para los temas oscuros** va bajo `:root:has(link[href*="dark-base.css"])`. Sus hojas se llaman `<tema>-dark-base.css` o
  `dark-base.css`.
- El HTML de una nota con colores propios de `ClientWin` (`<font color>`, `style`, `bgcolor`) se ve en oscuro sobre una hoja blanca:
  `--knt-paper`, con una regla `:has` en `knt-theme.css`.
- `.knt-markdown` nunca ensancha la página: `pre` y las tablas tienen su propio scroll, las palabras largas se parten y lo demás se
  desplaza dentro.
- La opción activa de un `RadzenSelectBar` usa el color principal (`knt-theme.css`).
- CSS:
  - `css/app.css`, solo lo que hace falta antes de arrancar Blazor;
  - `css/knt-theme.css`, los ajustes sobre el tema;
  - el CSS aislado de cada componente (`*.razor.css`).

## Formularios

- Controles:
  - `RadzenTextBox`, `RadzenTextArea`, `RadzenNumeric`, `RadzenDropDown`, `RadzenDatePicker`, `RadzenPassword`;
  - `RadzenSwitch` para los booleanos y `RadzenSelectBar` para elegir entre pocas opciones; junto a un botón de acción, opciones con `RadzenRadioButtonList` (un
    `RadzenSelectBar` al lado de **Buscar** se leía como otro botón: `NotesSearch`);
  - todos con `@bind-Value`, y detrás `<ValidationMessage For="..." />`.
- El buscador sin mayúsculas, porque las búsquedas de KNote no las distinguen, ni tampoco los acentos en el servidor.
- `KntField`:
  - `Label`;
  - `Component`, que es el `Name` del control;
  - `Required`, que pone el asterisco;
  - `Help`, una línea de ayuda;
  - el control ocupa el ancho del campo, sin `Style="width: 100%"`.
- `KntFormSection`: icono, título y una línea que dice para qué sirve.
- Varios campos en una fila: `RadzenRow Gap="1rem"` y un `RadzenColumn Size="12" SizeSM="n"` por campo.
- Referencias: `Folders/FolderForm`, `Attributes/AttributeForm`, `Notes/NoteTaskEditor`.
- Excepción, el panel de criterios junto a una lista (`Notes/NotesFilterCriteria`): `RadzenFormField` `Variant.Outlined` con `InputSize.Small`.
- `KntFolderPicker`: un campo con el botón «Change», que abre `KntFolderSelector`, y el de quitar, solo si se atiende `FolderReset`.
- Botones: `<RadzenStack Orientation="Orientation.Horizontal" JustifyContent="JustifyContent.End" Gap="0.5rem">`, sin clases de margen.
- Mensajes de validación de la propia página: `notificationService.Notify(...)`, con las duraciones de `KntNotifications`.

## Listas

### Listas de página

`RadzenDataGrid`, normalmente con `Density.Compact` y `AllowColumnResize`, dentro de `Shared/EntityList`:
- Pinta «cargando», «sin registros» y el error con Retry (`LoadFailed`, `Retry`). Sin él, una lectura fallida dejaba «cargando» para siempre.
- `Loading` y `NotRecordsFound` sustituyen sus textos.

Menú de acciones:
- Clic derecho: `CellContextMenu` → `KntActionsMenu.Open(...)` con una lista de `KntAction`, y `Danger` para borrar. El clic derecho también
  selecciona la fila.
- Fuera de una lista, el botón ⋮ de `KntActionsMenu`.
- En un árbol: `ItemContextMenu` (`KntFoldersTreeView.FolderActions`).
- Referencia: `Users/UsersIndex`.

Listas de administración:
- `AllowSorting`, con todo en memoria y sin paginar.
- `SelectionMode.Single` y la clase `knt-list`: sin rayado (`AllowAlternatingRows="false"`).
- Dentro de `Admin`, `knt-admin-list` les da el alto de la ventana (`Admin.razor.css`), salvo en «This computer». Con una segunda lista
  debajo (`Shared/KntSystemItems`, los tipos del sistema), las dos se reparten ese alto.

### Listas dentro de un editor

Los valores de un atributo, los recursos y las tareas:
- Cabecera `.knt-list-header` con cuántos hay y el botón de añadir.
- Filas con botones `Variant.Text`.
- `.knt-empty-state` dice cómo llenarla.
- Borrar pide confirmación.
- Iconos de `Shared/KntFileTypes` y `Shared/KntDataTypes`, ninguna imagen de fuera.

### Árbol de carpetas (`Shared/KntFoldersTreeView`)

- Las ramas abiertas van en `FolderDto.Expanded`, en el árbol cacheado en `AppState.FoldersTree`. Las cambian `Expand` y `Collapse`.
- Al cambiar la selección se abren una vez sus ancestros.
- La selección se compara por `FolderId`.

## Listas de notas (`Pages/Notes/NotesGrid`)

### Altura y datos

- Llena la altura de su contenedor: la página fija la suya con `calc(100vh - ...)`, contando con `--rz-layout-body-padding`, y no hace scroll.
- Datos con `LoadPage(page, order, ct)`:
  - virtualización de Radzen (`AllowVirtualization` + `LoadData`) sobre bloques de 50 notas cacheados;
  - el orden lo pone el servidor (`OrderColumn`/`OrderAscending`, `NoteOrderCriteria.SortableColumns`, y el número desempata);
  - se cancelan los bloques de una versión vieja de la lista y los de la página al salir.
- Una lista nueva es un `NotesGrid` nuevo (`@key`).

### Trampas de Radzen

- **El `SortOrder` de las columnas solo da el orden inicial**: cambiarlo mientras el grid recarga deja las filas viejas.
- **No se redibuja por su página salvo si cambia `Compact`** (`ShouldRender`): redibujarlo mientras Radzen carga filas lo deja vacío o con
  filas viejas.
- La marca de ese redibujado se limpia también en `OnAfterRender`. Si no, se pierde el siguiente redibujado propio.
- **Fila actual y teclado en `js/notesGrid.js`**, no en Radzen: su navegación cuenta las filas dibujadas y con virtualización se pierde.
- La posición de cada fila va en `data-knt-index`, porque `aria-rowindex` se estropea al redibujar.
- **Carga**:
  - `IsLoading` cuenta las cargas en curso (`loadsRunning`, con `finally`);
  - un bloque fallido deja `loadFailed`: sin filas, «could not be loaded» con Retry (`EmptyTemplate`); con filas, lo dice el resumen;
  - Retry es `RefreshAsync`: `RefreshDataAsync` vuelve a pedir lo que ya pidió.
- El velo de carga es del color de fondo y solo aparece pasados 300 ms (`knt-theme.css`): el gris de Radzen destellaba.
- Al salir, `DisposeAsync` guarda en `AppState` el desplazamiento, el orden y la nota (`NotesListPosition`).
- El desplazamiento lo va anotando `notesGrid.js`, porque al salir ya no están las filas.
- Una nota guardada en otra ventana recarga las filas a la vista con `RefreshAsync` + `StateHasChanged`: la virtualización recarga sin
  redibujar.

### Vista previa y splitter

- **Vista previa** (`NotePreviewPane`):
  - carga cuando la selección se para 250 ms;
  - la nota y su HTML llegan juntos (`NoteViewer.DescriptionHtml`) y la anterior se atenúa mientras tanto.
- **Splitter**:
  - **el tamaño de todos los paneles va fijado desde el principio**: Radzen reparte al registrar los paneles y uno añadido después no cabe;
  - el panel oculto se esconde con `knt-preview-hidden`, sin quitarlo, para que `NotesGrid` no se recree;
  - los tamaños se recuerdan con `Shared/KntPaneSizes`: `Size="@paneSizes[i]"` y `Resize="paneSizes.Resized"`. Radzen solo informa del
    panel arrastrado.
- Mismo problema en el asistente: el panel del chat lleva `Size="calc(100% - 90px)"`. Sin tamaño, Radzen le da el 100 % y la pregunta queda
  fuera de la vista.

### Acciones

- Editar y borrar comprueban el rol en `NotesGrid`: `Current`, `ViewCurrentAsync`, `EditCurrentAsync`, `DeleteCurrentAsync`.
- «View options» es `NotesViewOptionsMenu`, con `NotesPreviewToggle` y `NotesListViewToggle` (`AppState` + `localStorage`).
- Carpeta:
  - lo hacen los casos de uso de `Folders/FolderDialogs`, los mismos que en `FoldersIndex`;
  - tras un cambio se vuelve a leer el árbol.
- **Imprimir y exportar** (`NotesPrintExportMenu`):
  - la página le da el origen (`Request`) y `DefaultOrder`;
  - el componente añade el orden y la vista (`NotesGrid.CurrentOrder`, `Compact`);
  - `Server` vuelve a cargar la lista entera.
- Errores de carga: `.knt-load-error`, también en el árbol de `NotesTree`.

## Cabeceras, diálogos y tooltips

### Cabeceras

- `KntIndexHeader`:
  - `Section`;
  - `TextHead`/`Icon`, que los sustituyen;
  - `Subtitle`;
  - la botonera en `IndexMenu`.
- Dentro de `Admin`, el `CascadingValue` `KntCompactHeader = true` la saca compacta.
- Un formulario de página completa usa `ToolingHeader`.
- Botones con opciones (`RadzenMenuItem` con hijos):
  - `KntIndexHeader` les da el fondo y la forma de menú;
  - el último lleva `knt-menu-end`, para que el menú se abra hacia la izquierda.
- Separador: `knt-menu-separator`.

### Diálogos (`KntDialogFrame`)

- Partes: `Icon` (el de su `KntSection`), `Title`, `Subtitle` y el pie en `Footer`.
- `Framed` quita la barra de Radzen.
- Pie:
  - «Cancel» con `ButtonStyle.Base` y `Variant.Text`;
  - la acción principal con icono y `ButtonStyle.Primary`.
- El botón de cerrar queda fuera de la tabulación, para que Radzen enfoque el primer campo.
- Enter envía con `EditForm OnSubmit` + `ButtonType.Submit`.
- Resultado: `dialogService.Close(resultado)`, con `null` si se cancela.
- Confirmaciones: `dialogService.Confirm(...)`.
- Un contenido que se desplaza solo usa `Fill="true"`: alto de ventana y cuerpo sin scroll propio.
- Ejemplos: `TypesIndex` → `TypeEdit`, `NoteForm` → `NoteTaskEditor`, `KntFolderPicker` → `KntFolderSelector`.
- Los selectores abiertos desde otro diálogo (`KntFolderSelector`, `KntNoteSelector`) se cierran una sola vez.

### Tooltips

Con `tooltipService.Open(...)` en `MouseEnter`.

## Peticiones (complemento de `Client/CLAUDE.md`)

- `KntSingleFlight`:
  - una guarda por grupo de operaciones que no deben solaparse; `NoteForm` tiene una para la nota (en `NoteEdit`) y `tabsSaving` para las
    pestañas;
  - `IsBusy` va en el botón que guarda; los demás y Cancel quedan `Disabled`.
- Casos especiales:
  - el orden de una carpeta (`NotesTree.OnOrderChanged`) se guarda en el orden elegido y solo el último pendiente;
  - el guardado de la sesión del asistente (`AIAssistant.SaveSessionAsync`) se comparte: quien llega mientras se guarda espera a ese.
- Ejemplos:
  - `KntLatestRequest`: `NotePreviewPane`, `ViewMarkdown`, `NoteView`, las notas de `Index`, las listas de Admin, `KntNoteSelector` y la
    ruta de la carpeta en `NoteForm`;
  - la cancelación al salir, con su `CancellationTokenSource`: `NoteForm`, `NoteKAttributes`, `NoteEdit` e `Index.LoadFolders`;
  - el DTO en edición se aplica de una vez en `NoteForm.OnChangeNoteTypeActions` → `LoadNoteTypeAttributesAsync`;
  - `ChatRoomHub.SelectThreadAsync` aplica la misma idea fuera de HTTP: deja el último hilo elegido.
- `SendAsync`:
  - `SaveAsync` elige POST o PUT según el id (`Guid.Empty`, POST);
  - login y registro devuelven `UserTokenDto` en vez de `Result` (`success = false` con el motivo).
- `BaseService.ListReadTimeout` (60 s; el del `HttpClient` es de 100 s) lo usan `GetFilter`, `GetSearch`, `GetHomeNotesAsync`, `GetTreeAsync` y
  `GetHomeChildrenAsync`.

## Páginas

- `XxxEdit`/`XxxNew` se abren como página (`@page`) o como diálogo desde su `Index`.
- La base es `<base href="/KNote/" />`, a juego con `app.UsePathBase("/KNote")` de `Server`.
- Estado compartido en `store.AppState`, como `SelectedFolder`. A las ventanas no llega: se les pasa en la URL.
- Ventanas (`KntWindows`):
  - una por nota y uso, que se trae al frente sin recargarla;
  - en cascada (`openWindow`);
  - el script se carga de antemano en `KntWindows.StartAsync`, desde los dos layouts;
  - una ventana nueva, al guardar por primera vez, pasa a ser la de edición (`BecomeEditWindowAsync`);
  - la salida de `NoteEdit` cierra la ventana (`CloseAsync`), o va a Home si no la abrió un script;
  - el asistente y el chat room: una ventana de cada, y la principal vuelve a Home, para que no haya dos instancias escribiendo la misma
    sesión;
  - la página de la ventana (`AIAssistantWindow`, `ChatRoomWindow`) dibuja la de siempre con `InWindow="true"`.
- **`App.razor`**:
  - `AuthorizeRouteView` dibuja sus estados en su `DefaultLayout`, así que le pasa el de la página (`LayoutOf`): si no, una ventana saldría
    con los menús;
  - sin acceso, `Shared/KntAccessDenied`;
  - una ventana lo sabe por el `CascadingValue` `KntWindow`.

## El editor de Markdown (`Shared/KntMarkdownEditor`, `js/kntMarkdownEditor.js`)

- Motivo de no usar `RadzenMarkdownEditor`: unos 6 ms por KB y tecla. Con una nota de 130 KB eran unos 770 ms por tecla (medido en 12.1.2 y
  12.1.4).
- .NET recibe el texto pocas veces (`OnTextChanged`):
  - en el primer cambio, porque el aviso de cerrar pregunta a .NET de forma síncrona;
  - tras 300 ms sin teclear;
  - al perder el foco (`OnLeave`, con el cursor);
  - con `FlushAsync()`.
- El texto lo pone el script, al arrancar o con un texto nuevo de fuera.
- Herramientas y `Ctrl+B`/`I`/`K` usan `execCommand('insertText')`, para que entren en el deshacer del navegador.
- Sin el script, queda el `textarea` con `@onchange`.
- En `NoteForm` las pestañas se dibujan solo la elegida (`TabRenderMode.Server`). El cursor se guarda en un `KntMarkdownEditorState`:
  `InsertBlock` inserta un recurso ahí.
- El modo Design (WYSIWYG) no está: Enter crea un párrafo, que en Markdown es una línea en blanco más, y `ClientWin` muestra el Markdown línea a
  línea.
- LF del navegador frente a CR LF de la nota, y blancos del final: no son un cambio (`SameText`).
- El componente no se dibuja hasta saber el modo guardado (`StorageKey`, que aparte tiene `NoteTaskEditor`).

## `ViewMarkdown`

- Sin `DisableHtml`:
  - pide el HTML saneado (`IStore.Notes.HtmlAsync`);
  - Home recibe el suyo con `HomeNotes` y lo pasa con `SafeHtml`.
- Mermaid:
  - en `OnAfterRenderAsync`, solo si el HTML cambió y tiene diagramas;
  - `kntMermaid.render` descarga `mermaid.min.js` (unos 3,6 MB) la primera vez y redibuja al cambiar el tema.
- Con `DisableHtml`:
  - el Markdown se convierte en el navegador;
  - el HTML se ve como texto;
  - solo enlaces `http`, `https`, `mailto` y relativos, como `AiChatHtml` en `ClientWin`.
- Los enlaces a Internet llevan `knt-external-link` y se abren en otra pestaña.

## Informes imprimibles (`Shared/KntReportPreview`)

- `Server` genera una página HTML completa con la cultura del navegador.
- Se ve en un `iframe` con `sandbox="allow-same-origin allow-modals allow-popups allow-popups-to-escape-sandbox"`:
  - **sin scripts**, porque el HTML sale de las notas;
  - `allow-same-origin`, para que `js/kntReports.js` imprima;
  - `allow-modals`, sin el cual el navegador ignora `print()`.
- Se carga desde una URL `blob:`, **no con `srcdoc`**: en `srcdoc` los `#id` del índice apuntan a la app.
- Cerrar el diálogo cancela la petición.
- Un enlace `notes/number/N` del informe (`HygieneReport`) abre la nota en su pestaña: `kntReports.js` lo completa, porque en una URL `blob:` no hay
  base, y lo deja **sin `noopener`**: la pestaña nueva copia así la sesión de la ventana (`sessionStorage`); sin ella empezaría con la última
  iniciada, quizá de otro repositorio.
- `kntReports.downloadFile` guarda el CSV.

## Home (`Pages/Index`)

- Es pública, sin `[Authorize]`: sin sesión, el repositorio por defecto; con sesión, el de la sesión, porque decide el bearer.
- `MainLayout` lee el nombre del repositorio en cada cambio de sesión (`AppState.RepositoryName`: `null` mientras se lee, vacío si falla).
- El título sigue la página sin suscribirse a `LocationChanged`, porque el layout se redibuja en cada navegación.
- `Pages/HomeFolders` muestra Home y sus carpetas hijas; la elegida va en `AppState.HomeFolderId`.
- Descripción plegable (`Shared/KntCollapsible`, `js/kntCollapsible.js`):
  - `ResizeObserver`;
  - lo que se desplaza es `.rz-body`, no la ventana.
- En un móvil, `grid-template-areas` de `Index.razor.css`.

## Compilar y depurar (complemento)

- VS:
  - `KNote.Server`, en `https://localhost:44339/KNote`;
  - el `inspectUri` está en `Server/Properties/launchSettings.json`.
- VS Code:
  - `KNote.Web (Server + Client WASM)` es de tipo `dotnet` y requiere C# Dev Kit;
  - `KNote.Server` (`coreclr`) solo depura `Server`.
- `dotnet watch`: tarea `watch: Server`.
- `DisableBuildCompression`, en `Client` y en `Server`:
  - la compilación no hace las copias `.gz`, la publicación sí;
  - con el SDK 11.0.100 la copia de `dotnet.js` quedaba vieja: el navegador pedía `.wasm` que ya no existían (404, fallos de SRI);
  - si solo lo lleva `Client`, `Server` comprime los assets de `Client` al compilar y la publicación falla en
    `ApplyCompressionNegotiation` («Endpoints not found for compressed asset: _framework/blazor.webassembly.js.gz»).
- Instalable como app: `wwwroot/manifest.webmanifest`, `icons/` e `icon.svg`, enlazados en `index.html`. Sin *service worker*, porque no
  hace falta.
