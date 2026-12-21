# CLAUDE.md

Guía de `ClientWin`, la app de escritorio WinForms de KNote. Lee antes el `CLAUDE.md` raíz. El detalle de la UI (DPI, modo oscuro,
WebView2, informes, maquetado en código) está en `Docs/Dev/ClientWin-UI.md`, y el de cada funcionalidad en `Docs/Dev/` (secciones «En
ClientWin»). Los tests: `ClientWin.Tests/CLAUDE.md`.

## Arquitectura

- Cada caso de uso es un **`Ctrl`** (sufijo: `NoteEditorCtrl`, uno por fichero en `Controllers/`; el prefijo `Ctrl` es solo de las bases).
  No conoce WinForms: habla con su vista por una interfaz `IView*` (`Core/IViews.cs`) y recibe el `Store`.
- **Sin contenedor de DI**: todo se construye con `new` desde `Program.Main()`. Un caso de uso abre otro con `new SubCtrl(Store)` →
  configurar → `RunModal()`/`Run()` → resultado por evento o por `.Model`. Un menú llama directamente al `Ctrl` (`_ctrl.AddNote()`).

### Jerarquía de controladores (`Core/CtrlBase.cs`, `Core/CtrlViewBase.cs`)

```
CtrlBase
 └─ CtrlViewBase<TView>
     ├─ CtrlViewEmbeddableBase<TView>                     ventana o embebida en un panel
     │    ├─ CtrlSelectorBase<TView, TEntity>              seleccionar de una lista fija
     │    │    └─ CtrlSyncableSelectorBase<TView, TEntity> lista sincronizada con otras ventanas
     │    └─ CtrlManageListBase<TView, TEntity>
     └─ CtrlEditorBase<TView, TEntity>                    editar una entidad (Saved/Added/Deleted)
         └─ CtrlNoteEditorBase<TView, TEntity>
             └─ CtrlNoteEditorEmbeddableBase<TView, TEntity>   (solo NoteEditorCtrl)
```

- Ciclo de vida: `Run()` → `CheckPreconditions()` → `OnInitialized()` → `Finalize()`/`Dispose()`.
- **Elige la base por familia**: no repliques en el `Ctrl` concreto el guardado ni la selección genéricos. Un panel que solo captura datos y
  avisa con su propio evento hereda de `CtrlViewEmbeddableBase` (`NotesSearchParamCtrl`). Un selector de lista fija no hereda de
  `CtrlSyncableSelectorBase`. Lo que no encaja hereda de `CtrlBase` y gestiona su vista (`KntChatCtrl`, `KNoteAIAssistantCtrl`…).
- **Sub-controladores y sub-vistas que deban limpiarse solos son *campos* de esos tipos** (o llevan `[ResetControllerField]`):
  `FinalizeViewsController()` los busca por reflexión, solo en campos.
- **Un editor modal sobre `KntEditorForm` llama a `Finalize()` en `SaveModel` cuando guarda bien**: si no, el formulario se cierra con
  `ViewFinalized = false`, `TryCancelEdition` pone `DialogResult = Cancel` y quien espera `EControllerResult.Executed` no lo ve nunca.

### Vistas: `IView*` y la fábrica

- `IFactoryViews` solo tiene `Registry` (`Core/ViewFactoryRegistry`). **Un `Ctrl` nuevo no toca `IFactoryViews`**: registra su fábrica en el
  constructor de `FactoryViewsWinForms` y la resuelve en `CreateView()`:
  `=> Store.FactoryViews.Registry.Resolve<NoteEditorCtrl, IViewNoteEditorEmbeddable<NoteExtendedDto>>(this);`
- **Acoplamiento asimétrico a propósito**: el `Form` recibe el `Ctrl` concreto y lo llama directamente; el `Ctrl` solo ve la interfaz
  `IView*`.
- No metas capacidades opcionales en las interfaces genéricas: van en una interfaz aparte (`IFolderAndRepositoryDisplay`), combinada donde
  haga falta.
- **Al añadir un caso de uso, en este orden**: interfaz `IView*` (si no sirve una genérica) → registro en `FactoryViewsWinForms` → `Ctrl` en
  `Controllers/` con la base adecuada y su `[KntAuthorize]` si es de nivel superior → `Form` en `Views/` → su fila en
  `ClientWin.Tests/ControllerAuthorizationMatrixTests`.

## `Store` (`Core/Store.cs`)

- Guarda una colección de `ServiceRef` (varios repositorios abiertos a la vez), en `ServiceRefRegistry`. Cada `ServiceRef` construye su
  `IKntService`, y al construirse lee de su BD el `RepositoryId` y el nombre.
- **`RepositoryId` es la clave** de un repositorio en todo lo que se guarda o se busca (`GetServiceRefByRepositoryId`). No es `IdServiceRef`,
  que solo vale mientras la app está abierta. Busca **por nombre solo donde lo escribe el usuario** (las funciones de KntScript,
  `KNoteScriptLibrary`). **Dos repositorios enlazados no pueden tener el mismo `RepositoryId`** (una copia de una BD lo comparte):
  `RepositoryEditorCtrl` lo rechaza y `Program.LinkRepositoriesAsync` abre solo el primero.
- **Difundir cambios**: hereda de `CtrlEditorBase` (publica `EntitySaved<T>`/`EntityAdded<T>`/`EntityDeleted<T>` en `Store.Events`, el
  `DomainEventBus`) o publica tus mensajes en `Store.Events`. **`Store` no conoce tipos concretos de controlador**: no añadas relés
  especiales. Los comandos del `Service` se republican como `ServiceCommandExecuting`/`Executed` (suscriptor de referencia: `MonitorCtrl`).
- También: `ControllerRegistry` (los `Ctrl` vivos), `Store.KntTextUtils` (sin envoltorios en `Store`), `Settings`/`State`, `Security` y
  `Jobs` (el motor de trabajos de la app, `Core/DesktopJobs`).

## Configuración persistida (`Settings` / `State`)

- Vive en `%LocalAppData%\KNote` (`AppUserDataPath`), en **dos ficheros XML** que `Store.LoadConfig`/`SaveConfig` leen y escriben con
  `Core/AppConfigStorage`:
  - `KNoteData.config` ← `Store.Settings` (`AppUserSettings`, en `Model/Config`): lo que **configura el usuario**. Solo se reescribe si los
    ajustes cambian de verdad.
  - `KNoteState.config` ← `Store.State` (`AppUserState`): lo que **recuerda la app**. Se reescribe en cada `SaveConfig()`.
- `Core/XmlConfigFile`: guardado atómico con fichero temporal; deja el anterior como `.bak` y lo carga si el fichero no se puede leer.
- **El nombre y el id de un repositorio no se guardan aquí**: viven en su BD (`RepositoryRef.Name` y `RepositoryId` son `[XmlIgnore]`). La
  compatibilidad con el antiguo `<Alias>` (`RepositoryRef.LegacyAlias`, `AppInfoAlarmRowRepositoryMigration`) lleva el marcador
  `LEGACY(repository-alias)` y se quitará cuando todas las instalaciones hayan abierto sus repositorios con esta versión.
- **`Settings.Repositories.Assistant`** es el **repositorio del catálogo** (en la interfaz, Options › Advanced › «Catalog repository»;
  `CatalogRepositoryOption`): plantillas, código, prompts y asistentes. Tiene su propia copia de la configuración, se abre sin autorización
  por usuario y solo se lee. Nunca es `null`: sin configurar, su `ConnectionString` es `null`.
- **Secretos** (`SmtpPassword`, `AiProviderRef.ApiKey`, los tokens del chat room, las `ConnectionString` con `Password=`/`Pwd=`): cifrados
  con DPAPI (usuario actual) como `dpapi:<base64>`, **solo en la capa de fichero** (`AppUserSettingsSecrets` + `DpapiSecretProtector`); en
  memoria y en la UI, texto plano. **`Model` no conoce el cifrado** (lo comparten `Server` y `Client`). Sin prefijo, se lee en claro y se
  cifra al guardar; si no se puede descifrar (otro usuario o equipo), se vacía y se avisa.
- **Añadir un ajuste**: si lo escribe el usuario va en `AppUserSettings`; si lo recuerda la app, en `AppUserState`. Siempre con valor por
  defecto en la clase (un fichero anterior debe cargar sin él). Si es un secreto, en `AppUserSettingsSecrets.Secrets(...)`; si lo edita
  Opciones, en `Core/OptionsModel` (`From`/`ApplyTo`). Tests: `AppConfigStorageTests`, `ConfigSerializationTests`.
- **Formato antiguo (V1)**, un único `KNoteData.config` con raíz `<AppConfig>`: `AppConfigStorage.Load` lo migra a los dos ficheros y deja
  `KNoteData.config.v1.bak` sin secretos. **`Model/Config/Legacy/AppConfigV1` es el lector congelado**: conserva sus erratas (`Respository`,
  `Managment`, `Ascendig`); no lo renombres ni lo quites mientras haya instalaciones por migrar. Lo cubre el fixture
  `ClientWin.Tests/Fixtures/KNoteData.v1.config`.
- **`Store.SaveConfig()` escribe en la configuración real del usuario**: un test, un harness o un programa de pruebas nunca la llama. Los
  `Ctrl` que guardan exponen un `SaveSettings` `internal` que los tests sustituyen, y un WinExe de pruebas termina con `Environment.Exit`
  (cerrar su ventana como un usuario guardaría).

## Convenciones de código

- **Errores**: los `Ctrl` capturan la excepción y llaman a `View.ShowInfo(...)`; no la propagan (salvo `ThrowKntException`). **El `bool` de
  `SaveModel`/`DeleteModel`/`LoadModelById` refleja el resultado de verdad**: `if (response.IsValid) { ...; return true; } else {
  View.ShowInfo(response.ErrorMessage); return false; }`.
- **Async**: lo que toca `IKntService` es `async Task`; los manejadores de UI, `async void`. Sin `ConfigureAwait`: se depende del
  `SynchronizationContext` de WinForms. El trabajo largo va por el motor de trabajos (ver el `CLAUDE.md` raíz), no por un `Task.Run` propio.
- **Varios repositorios**: no supongas un servicio ambiente; `NewModel`, `LoadModelById` y `LoadEntities` reciben el `IKntService`.
- **Embebido**: un `Form` que solo se usa embebido (`PanelView()`) nunca crea su ventana, y su `BeginInvoke`/`Invoke` lanza
  `InvalidOperationException`. Usa el del control que recibe el evento o comprueba `IsHandleCreated`.
- **Ruta de una carpeta**: la calcula `Service` (`Folders.GetPathAsync`), la misma que en la Web.

## UI: reglas que se aplican siempre (detalle y motivos en `Docs/Dev/ClientWin-UI.md`)

- **DPI**: la app es `SystemAware` (**no `PerMonitorV2`**). Un tamaño puesto en código pasa por `LogicalToDeviceUnits`; lo que tiene que
  caber en otro control se mide sobre el contenedor. Menús contextuales con `Utils/KntContextMenuStrip`. Botones al pie de las ventanas
  hechas en código con `Views/FooterButtons`, **sin `AutoSize`**.
- **Iconos**: de `KntIcons`, en código y nunca en el diseñador; tampoco el `Icon` de la ventana (lo pone `KntForm`).
- **Modo oscuro** (`Utils/AppTheme`): se aplica al arrancar. Los controles añadidos tras el `Load` necesitan `AdjustControlsForDarkMode`.
  **No desactives un `ListView`**. Usa `SystemColors.*`, nunca colores fijos.
- **WebView2**: **nada modal después de un `await` de WebView2**: la continuación corre dentro de su callback y un `MessageBox` mata el
  proceso. Antes, `await LeaveWebView2CallbackAsync()`. HTML de las notas siempre saneado; sin scripts salvo los diagramas (con CSP). **Las
  citas `#123` nunca en el editor HTML**: el enlace se guardaría en la nota.
- **Listas y pestañas**: `Utils/KntListView` si la lista se rellena mientras se puede pulsar. `AutoGenerateColumns = false` después de
  configurar las columnas. `SelectedIndex`, no `SelectTab`. Cursor de espera con `Core/WaitCursor`.
- **Maquetado en código**: lo visible lo decide el estado del `Ctrl`, no `Visible`.
- **Textos** (ver `Docs/Dev/Localizacion.md`): en `Resources/WinTexts.resx`, con sus traducciones. Los del diseñador se ponen en el
  `ApplyTexts()` del `Form.Texts.cs` del formulario, tras `InitializeComponent()`; el diseñador sigue en inglés y
  `ClientWin.Tests/FormTextsTests` comprueba que dicen lo mismo. Los literales que son nombres (`DisplayMember`, `DataPropertyName`, el
  `Name` de una columna) no se traducen. El idioma (`GeneralConfig.UiLanguage`) se aplica en `Program.Main` antes del splash; cambiarlo
  reinicia la app.

## Autorización (detalle en `Docs/Dev/Autorizacion-y-cuentas.md`)

- **Casos de uso → controladoras**: el `Ctrl` de nivel superior lleva `[KntAuthorize(rol, ámbito)]`. `CheckPreconditions()` lo comprueba con
  `CheckAccess()` y, si no llega, avisa, finaliza y **no crea la vista**. **Sin atributo, el `Ctrl` es un caso de uso incluido** y decide
  quien lo incluye. Un caso de uso que no arranca por `Run()` llama a `CheckAccess()` antes de pedir nada. Un `Ctrl` sobre `CtrlBase` con
  vista propia no la muestra si `!PreconditionsMet`.
- **Operaciones → comandos del `Service`**: un resultado denegado (`Result.NotAuthorized`) se avisa con `CtrlViewBase.ShowResultError`. Un
  lote se corta con `KntNotAuthorizedException.ThrowIfNotAuthorized`.
- **Las vistas no saben nada de seguridad**: todos los menús siguen habilitados y el aviso sale al usarlos. La contraseña, solo en memoria.
- **Excepciones, cada una en un único punto**: `Store.CanRunScripts`, lo que arranca solo y `NoteEditorCtrl.ConsultMode`.
- **Caso de uso nuevo**: atributo o incluido, y su fila en `ControllerAuthorizationMatrixTests` (falla hasta que la añadas).

## Funcionalidades

- **Informes**: **uno nuevo no necesita vista ni `Ctrl`**: generador puro en `KNote.Reports` (con tests) + `ReportPreviewCtrl.ShowAsync`.
  Texto del usuario por `ReportHtml.Encode`; en una caja de margen, `ReportHtml.CssString`.
- **KNote Atlas** (`AtlasCtrl`/`AtlasForm`): una parte nueva es otra sección de la lista. Si tiene lógica propia, va en un `Ctrl` incrustado
  como las del Admin.
- **Asistente de IA** (`Docs/Dev/Atlas-asistente.md`): `Core/KNoteAiToolsHost` hace `Post` al contexto de UI capturado antes de crear un
  `Ctrl`; abre notas con `LoadModelById(..., false)` + `Run()`; no cambia una nota abierta en un editor. **Cerrar la ventana no para la
  respuesta** (termina y se guarda): solo el botón Stop.
- **Alarmas, chat room, trabajos, historial, búsqueda y documentos**: ver su documento en `Docs/Dev/`, sección «En ClientWin».

## Compilar y probar

- Con la app abierta, `bin\Debug` está bloqueado: compila con `-p:OutDir=<carpeta>`. Lo que el código no explica: Clean + Rebuild.
- Medir o capturar una ventana sin la app: un WinExe de pruebas (ver `Docs/Dev/ClientWin-UI.md`) que **termina con `Environment.Exit`**.
