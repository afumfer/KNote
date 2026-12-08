# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this project
(`ClientWin`, la app de escritorio WinForms de KNote). Ver también el `CLAUDE.md` de la raíz del repo para
el contexto general de la solución y el patrón Repository intercambiable Dapper/EF.

## Idea central de la arquitectura

`ClientWin` organiza cada caso de uso (editar una nota, seleccionar una carpeta, gestionar mensajes...) en
una clase **controladora** con sufijo `Ctrl` (p. ej. `NoteEditorCtrl`, `FolderEditorCtrl`,
`NotesSelectorCtrl`). Estas clases:

- Implementan el flujo del caso de uso (cargar, guardar, cancelar, seleccionar, etc.).
- Heredan de una jerarquía de clases base abstractas (`Ctrl*Base`) que aportan comportamiento genérico
  compartido por familias de casos de uso (editar entidad, seleccionar entidad, editar nota...).
- No conocen WinForms directamente: hablan con su UI a través de una interfaz `IView*`, cuya
  implementación concreta les entrega una **factory** (`IFactoryViews`/`FactoryViewsWinForms`).
- Reciben una referencia a `Store`, que mantiene el estado global de la app, actúa de mediador entre
  controladores, y da acceso a la capa `Service` (persistencia vía `IKntRepository`, más lógica de negocio).

No existe contenedor de inversión de control: todo el grafo de objetos (`Store`, la factory, cada `Ctrl`,
cada `Form`) se construye a mano con `new`, empezando en `Program.Main()`.

## Estructura de carpetas

```
ClientWin/
├── Program.cs              – composition root: crea Store, FactoryViewsWinForms y el Ctrl raíz
├── Controllers/            – UNA clase concreta "*Ctrl" por caso de uso, un archivo por clase
├── Core/
│     CtrlBase.cs           – raíz de la jerarquía de controladores
│     CtrlViewBase.cs       – resto de la jerarquía (editor/selector/embeddable/nota)
│     IViews.cs             – interfaces IView* que implementan las vistas
│     IFactoryViews.cs      – contrato de la factory de vistas
│     FactoryViewsWinForms.cs – implementación WinForms de la factory
│     Store.cs              – estado global, mediador entre controladores, acceso a Service
│     KNoteScriptLibrary.cs – funciones expuestas al motor de scripting KntScript
│     Reports/              – lo propio de ClientWin de los informes (ver "Informes imprimibles"; los generadores
│                             están en el proyecto compartido `Reports/`, `KNote.Reports`)
├── Views/                  – Forms de WinForms (uno o varios `IView*` implementados por Form)
├── Utils/, Resources/, AutoKntScripts/, Properties/, Log/
```

No hay carpetas separadas `Interfaces/`/`Factory/` ni organización por feature: es organización por capa
(`Controllers`, `Core`, `Views`), con namespace por carpeta (`KNote.ClientWin.Controllers`,
`KNote.ClientWin.Core`, `KNote.ClientWin.Views`).

**Nota de nomenclatura**: el sufijo `Ctrl` va al final del nombre (`NoteEditorCtrl`, no `CtrlNote`). El
prefijo `Ctrl` se reserva para las clases base abstractas (`CtrlBase`, `CtrlEditorBase`, `CtrlSelectorBase`,
...).

## Jerarquía de clases base de controladores

Todas son `abstract` y genéricas sobre el tipo de vista (y, desde `CtrlEditorBase` hacia abajo, también
sobre el tipo de entidad/DTO). Viven en `Core/CtrlBase.cs` y `Core/CtrlViewBase.cs`:

```
CtrlBase
 └─ CtrlViewBase<TView>
     ├─ CtrlViewEmbeddableBase<TView>                    (TView : IViewEmbeddable)
     │    ├─ CtrlSelectorBase<TView, TEntity>
     │    │    └─ CtrlSyncableSelectorBase<TView, TEntity>     (TView : IViewSelector<TEntity>)
     │    └─ CtrlManageListBase<TView, TEntity>
     └─ CtrlEditorBase<TView, TEntity>                   (TEntity : SmartModelDtoBase, new())
         └─ CtrlNoteEditorBase<TView, TEntity>
             └─ CtrlNoteEditorEmbeddableBase<TView, TEntity>   (TView : IViewEmbeddable)
```

- **`CtrlBase`**: `Store`, `ControllerId`/`ControllerName`, `EControllerState`, `EmbededMode`. Ciclo de
  vida `Run()` → `CheckPreconditions()` → `OnInitialized()` (virtuales, para sobrescribir en cada Ctrl
  concreto) → `Finalize()`/`Dispose()`. El constructor `CtrlBase(Store store)` se auto-registra con
  `Store.AddController(this)`. `FinalizeViewsController()` usa reflexión para encontrar **campos** (no
  propiedades) de tipo `CtrlBase`/`IViewBase` en la clase derivada, finalizarlos/cerrarlos y anularlos —
  si un controlador guarda sub-controladores o sub-vistas para que se limpien solos, deben ser campos de
  esos tipos exactos (o marcarse con `[ResetControllerField]`).
- **`CtrlViewBase<TView>`**: posee la vista de forma perezosa vía el método abstracto `CreateView()` — este
  es el punto donde cada Ctrl concreto resuelve su vista contra `Store.FactoryViews.Registry`. `Run()` llama a
  `View.ShowView()`; `RunModal()` a `View.ShowModalView()`.
- **`CtrlViewEmbeddableBase<TView>`**: para vistas que pueden mostrarse como ventana flotante o embebidas en
  un panel (`ConfigureWindowMode()`/`ConfigureEmbededMode()` según `EmbededMode`). Úsala directamente (con
  `TView = IViewEmbeddable`) para paneles que solo capturan datos y notifican al padre con un evento propio
  — no repliques la semántica de "seleccionar un elemento de una colección" de `CtrlSelectorBase` si el
  caso de uso no es eso. Ejemplos: `NotesSearchParamCtrl` (búsqueda rápida), `NotesFilterParamCtrl`
  (filtro estructurado) — ambos con evento propio (`SearchApplied`/`FilterApplied`) en vez de
  `EntitySelection`.
- **`CtrlSelectorBase<TView, TEntity>`** — familia "seleccionar entidad": `SelectedEntity`,
  `ListEntities`, abstracto `LoadEntities`, eventos
  `EntitySelection`/`EntitySelectionDoubleClick`/`EntitySelectionCanceled`. Por sí sola sirve para un
  selector de lista fija cargada una vez (`TView` puede ser el propio `IViewEmbeddable`, sin más).
  Ejemplo: `NoteTypesSelectorCtrl`.
- **`CtrlSyncableSelectorBase<TView, TEntity>`** (`TView : IViewSelector<TEntity>`) — añade los
  abstractos `SelectItem`/`RefreshItem`/`AddItem`/`DeleteItem`, para selectores cuya lista se mantiene
  sincronizada en caliente con altas/bajas que ocurren en otra ventana mientras el selector sigue
  abierto. Ejemplos: `NotesSelectorCtrl`, `FoldersSelectorCtrl`. Mantenla separada de
  `CtrlSelectorBase`: un selector de lista fija (`NoteTypesSelectorCtrl`) no tiene forma de implementar
  estos cuatro miembros con sentido — antes de este split los tenía como `throw new
  NotImplementedException()`, un contrato que no encajaba con el caso de uso real.
- **`CtrlEditorBase<TView, TEntity>`** — familia "editar entidad": `Model` (perezoso, `new()`),
  `IKntService Service`, `ServiceRef` (resuelto vía `Store.GetServiceRef(...)`), abstractos
  `LoadModelById`/`NewModel`/`SaveModel`/`DeleteModel`, eventos
  `SavedEntity`/`AddedEntity`/`DeletedEntity`/`EditionCanceled`. Ejemplos: `AttributeEditorCtrl`,
  `MessageEditorCtrl`, `TaskEditorCtrl`, `ResourceEditorCtrl`, `RepositoryEditorCtrl`,
  `NoteAttributeEditorCtrl`, `OptionsEditorCtrl`, `PostItPropertiesCtrl`.
- **`CtrlNoteEditorBase<TView, TEntity>`**: añade `GetFolder()` (abre un `FoldersSelectorCtrl` modal para
  elegir carpeta). Ejemplos: `FolderEditorCtrl`, `PostItEditorCtrl`.
- **`CtrlNoteEditorEmbeddableBase<TView, TEntity>`**: combina editor de nota + embebible. Único
  descendiente: **`NoteEditorCtrl`**, el caso de uso principal de la app.

Algunos controladores no encajan en editor/selector y heredan directamente de `CtrlBase`
(`HeavyProcessCtrl`, `KntChatCtrl`, `KNoteAIAssistantCtrl`, `KntHttpClientCtrl`, `KntLabCtrl`,
`KntServerCOMCtrl`, `MessagesManagementCtrl`), gestionando su vista manualmente si la necesitan.

Al crear un nuevo caso de uso: elige la clase base según la familia (editor/selector/nota) — no repliques
lógica de guardado/selección genérica dentro del Ctrl concreto, eso vive en la base.

## Vistas: interfaces `IView*` + Factory

Todas las interfaces viven en `Core/IViews.cs` (el propio archivo tiene un `//TODO: refactor view
hierarchy`, considérala provisional):

```csharp
public interface IViewBase
{
    void ShowView();
    Result<EControllerResult> ShowModalView();
    void RefreshView();
    void OnClosingView();
    DialogResult ShowInfo(string info, string caption = "KNote", ...);
}

public interface IViewEmbeddable : IViewBase
{
    Control PanelView();
    void ConfigureEmbededMode();
    void ConfigureWindowMode();
}

public interface IViewEditor<T> : IViewBase { ... }
public interface IViewEditorEmbeddable<T> : IViewEmbeddable { ... }
public interface IViewSelector<TItem> : IViewEmbeddable { ... }
```

Más interfaces específicas de un caso de uso concreto: `IViewKNoteManagement`, `IViewPostIt<T>`,
`IViewChat`, `IViewChatRoom` (`IViewChat` + los refrescos del chat room), `IViewServerCOM`, `IViewHeavyProcess`,
`IViewNotesSelector` (`IViewSelector<NoteMinimalDto>` +
`INotesListSnapshotProvider`, ver "Informes imprimibles").

`IFactoryViews` (`Core/IFactoryViews.cs`) históricamente declaraba **una sobrecarga de `View(...)` por cada
Ctrl concreto** (resolución por el tipo estático del controlador), más un par de vistas auxiliares de
`KNoteManagementCtrl` (`NotifyView`, `AboutView`) — con el inconveniente de que cada caso de uso nuevo
obligaba a tocar esa interfaz. Tras el refactor (Fases 4 y 4b), **`IFactoryViews` ya no declara ninguna
sobrecarga**: se ha quedado reducida a un único miembro, `ViewFactoryRegistry Registry { get; }`
(`Core/ViewFactoryRegistry.cs`), un mapa genérico `(tipo de Ctrl, key opcional) → Func<Ctrl, View>` (la
`key` distingue los tres registros de `KNoteManagementCtrl`: vista principal, `Notify`, `About`).
`FactoryViewsWinForms` (`Core/FactoryViewsWinForms.cs`), su única implementación, registra las 25
fábricas existentes en su constructor y no expone ya ningún método `View(...)`:

```csharp
// Constructor de FactoryViewsWinForms — todo lo que queda de la fábrica
Registry.Register<NoteEditorCtrl, IViewNoteEditorEmbeddable<NoteExtendedDto>>(c => new NoteEditorForm(c));
Registry.Register<KNoteManagementCtrl, IViewBase>(c => new NotifyForm(c), key: "Notify");
...
```

Los 25 `Ctrl` existentes resuelven su vista directamente contra el registro desde `CreateView()` (o desde
su propiedad de vista perezosa, en los pocos controladores como `KntChatCtrl`/`HeavyProcessCtrl` que no
heredan de `CtrlViewBase<TView>`):

```csharp
protected override IViewNoteEditorEmbeddable<NoteExtendedDto> CreateView()
    => Store.FactoryViews.Registry.Resolve<NoteEditorCtrl, IViewNoteEditorEmbeddable<NoteExtendedDto>>(this);
```

`IViewNoteEditorEmbeddable<T>`/`IViewPostItEditor<T>` (`Core/IViews.cs`) son así: `IViewEditorEmbeddable<T>`/
`IViewPostIt<T>` combinadas con `IFolderAndRepositoryDisplay` (un único método,
`RefreshFolderAndRepositoryDisplayAsync()`, para repintar solo la ruta de carpeta/nombre de repositorio sin
disparar un `RefreshView()` completo). Esa capacidad se mantiene fuera de `IViewEditorEmbeddable<T>`/
`IViewPostIt<T>` a propósito — son contratos genéricos con más implementaciones (p. ej.
`PostItPropertiesForm : IViewPostIt<WindowDto>`, que edita el estilo de la ventana, no una nota) que no
tienen carpeta/repositorio que mostrar y no deberían verse obligadas a implementar ese miembro.

**Un `Ctrl` nuevo no toca `IFactoryViews`** — nunca ha hecho falta desde que se retiraron todas las
sobrecargas: solo hay que registrar su fábrica (típicamente en el constructor de `FactoryViewsWinForms`)
y resolverla desde `CreateView()` con el mismo patrón de arriba.

El `Form` concreto (en `Views/`) recibe el **controlador concreto** en su constructor y lo llama
directamente (`_ctrl.MetodoX()`), mientras que el Ctrl solo ve al `Form` a través de la interfaz `IView*`.
Es un acoplamiento asimétrico a propósito: View → Ctrl concreto (referencia directa), Ctrl → View (solo
interfaz), que es lo que permite sustituir WinForms por otro framework sin tocar `Controllers/`.

**Al añadir un caso de uso nuevo hay que tocar, en este orden**: interfaz `IView*` (si no hay una genérica
que sirva) → registro en `ViewFactoryRegistry` (vía el constructor de `FactoryViewsWinForms`) → clase
`Ctrl` en `Controllers/` heredando de la base adecuada, resolviendo su vista contra el registro, con su
`[KntAuthorize]` si es un caso de uso de nivel superior (ver "Autenticación y autorización") → `Form` en
`Views/` implementando la interfaz.

## `Store` (`Core/Store.cs`)

`Store` es el estado global y el mediador entre controladores; **no** guarda un único servicio, sino una
colección de `ServiceRef` (la app puede tener varias bases de datos de notas abiertas a la vez). Desde el
refactor incremental documentado en el plan de mejora de este archivo (ver más abajo), parte de lo que
antes eran campos/lógica directos de `Store` vive en clases auxiliares propias, con `Store` delegando en
ellas y manteniendo su API pública sin cambios para el resto del código:

- `ServiceRefRegistry` (`Core/ServiceRefRegistry.cs`) — posee la colección de `ServiceRef` y las consultas
  básicas (`GetById`/`GetByRepositoryId`/`GetByName`/`GetFirst`/`GetAll`); `Store.AddServiceRef`/
  `RemoveServiceRef`/`GetServiceRef(Guid)`/`GetServiceRefByRepositoryId`/`GetServiceRef(name)`/
  `GetFirstServiceRef()`/`GetActiveOrDefaultService()` delegan en ella. Cada `ServiceRef` (en
  `Service/Core/ServiceRef.cs`) construye su `IKntService`, que a su vez usa un `IKntRepository` (Dapper o EF,
  según `RepositoryRef.Orm`) — así es como `Store`/los controladores llegan finalmente a la capa de persistencia.
- **Identidad de un repositorio.** Construir un `ServiceRef` abre su base de datos y lee de ella
  (`LoadRepositoryInfo`) su `RepositoryId` y su `Name` (`DB_REPOSITORYID`/`DB_REPOSITORYNAME`, ver el `CLAUDE.md`
  raíz); no salen de la configuración. **`RepositoryId` es la clave** de un repositorio en todo lo que se guarda
  o se busca (las filas de `AppInfoAlarmRow` en `KNoteState.config`, `Store.GetServiceRefByRepositoryId`); no lo
  confundas con `IdServiceRef`, que solo identifica el `ServiceRef` mientras la app está abierta. El nombre es
  lo que se muestra y puede cambiar (otro cliente puede renombrar una base de datos compartida): búscalo por
  nombre solo donde lo escribe el usuario (las funciones de KntScript, `KNoteScriptLibrary`). Dos repositorios
  enlazados no pueden tener el mismo `RepositoryId` (una copia de una base de datos lo comparte):
  `RepositoryEditorCtrl` lo rechaza al enlazar o crear y `Program.LinkRepositoriesAsync` abre solo el primero.
  El editor exige un nombre único entre los enlazados al crear y editar (al editar lo guarda en la base de datos
  con `SystemValues.SaveRepositoryNameAsync`, Admin); al enlazar no lo pide.
- `ControllerRegistry` (`Core/ControllerRegistry.cs`) — posee la colección de `CtrlBase` vivos;
  `Store.AddController`/`RemoveController` delegan el almacenamiento ahí, y operaciones transversales como
  `SaveActiveNotes()`, `SaveAndCloseActiveNotes()`, `HidePostIts()`/`ActivatePostIts()` iteran sobre
  `_controllerRegistry.All`.
- `KntTextUtils` (`Core/KntTextUtils.cs`) — utilidades puras de texto/fichero (`TextToDateTime/Int/Double`,
  `ExtractUrlFromText`, `ExtensionFileToFileType`, `IsSupportedFileTypeForPreview`), expuestas como
  `Store.KntTextUtils` (propiedad *lazy*, una única instancia por `Store`: `_kntTextUtils ??= new
  KntTextUtils();`). `Store` **no** tiene métodos envoltorio para esto — los que había (`Store.TextToInt(...)`,
  etc.) se retiraron a propósito; los ~20 puntos de uso en `Controllers/`/`Views/` llaman a
  `Store.KntTextUtils.TextToInt(...)` directamente. Se eligió esta vía (propiedad instanciable) en vez de
  dejar `KntTextUtils` como `static class` invocada sin pasar por `Store`, porque para el dominio de KNote
  conviene que estas utilidades sean descubribles como parte de `Store` (autocompletado `Store.` →
  `KntTextUtils`) en vez de exigir conocer y referenciar una clase estática suelta.
- `DomainEventBus` (`Core/DomainEventBus.cs`), expuesto como `Store.Events` — bus de publicación/suscripción
  genérico (`Subscribe<TMessage>`/`Unsubscribe<TMessage>`/`Publish<TMessage>`). `CtrlEditorBase<TView,
  TEntity>.OnSavedEntity`/`OnAddedEntity`/`OnDeletedEntity` publican `EntitySaved<TEntity>`/
  `EntityAdded<TEntity>`/`EntityDeleted<TEntity>` en él, además de disparar los eventos CLR
  `SavedEntity`/`AddedEntity`/`DeletedEntity` de siempre — por vivir en la base genérica, esto aplica a los
  8 editores (`NoteEditorCtrl`, `PostItEditorCtrl`, `TaskEditorCtrl`, etc.), no solo a Note/PostIt.
  `NoteEditorCtrl`/`PostItEditorCtrl` también publican `PostItEditRequested`/`ExtendedEditRequested`
  (mensajes específicos de la transición nota↔post-it) desde sus propios `OnPostItEdit`/`OnExtendedEdit`.
  **`Store.AddController`/`RemoveController` ya no conocen ningún tipo concreto de controlador** — el
  antiguo relé especial-caseado (`if (controller is NoteEditorCtrl) ...` más los eventos
  `Store.SavedNote`/`DeletedNote`/`AddedPostIt`/etc.) se ha retirado; `KNoteManagementCtrl` y los propios
  `NoteEditorCtrl`/`PostItEditorCtrl` (que necesitan enterarse de que una nota se borró en otra ventana)
  ahora se suscriben directamente a `Store.Events`. Un controlador nuevo que quiera difundir sus cambios
  no necesita tocar `Store`: le basta con heredar de `CtrlEditorBase` (para Saved/Added/Deleted) o publicar
  sus propios mensajes en `Store.Events` (para eventos específicos de su dominio).
  `IKntService.CommandExecuting`/`CommandExecuted` (`Service/Core/IKntService.cs` — disparados por
  `KntServiceBase.ExecuteCommand` alrededor de cada uno de los ~80 comandos de
  `Service/ServicesCommands/`, sirve por igual a `Server`) se republican también en `Store.Events` como
  `ServiceCommandExecuting`/`ServiceCommandExecuted`: `Store.AddServiceRef`/`RemoveServiceRef` se
  suscriben/desuscriben por cada `ServiceRef` que gestionan. Ver `MonitorCtrl` como suscriptor de
  referencia de ambos tipos de evento.
  Los propios eventos de coordinación de `Store` (ciclo de vida de controladores/`ServiceRef`, el canal
  de "toast") también pasan por aquí en vez de por `event EventHandler<T>` propios de `Store`:
  `ControllerAdded`/`ControllerRemoved`/`ControllerStateChanged` (`Store.AddController`/`RemoveController`
  más el relé `Controller_StateCtrlChanged` de cada `CtrlBase.StateControllerChanged`),
  `ServiceRefAdded`/`ServiceRefRemoved` (`Store.AddServiceRef`/`RemoveServiceRef`) y
  `ControllerNotification` (canal genérico de "toast" que cualquier Ctrl puede disparar vía
  `CtrlBase.NotifyMessage` → `Store.OnControllerNotification`).
- `FolderWithServiceRef ActiveFolderWithServiceRef` / `SelectedNotesInServiceRef
  ActiveFilterWithServiceRef` — selección activa compartida (carpeta/filtro actuales), cambiada vía
  `ChangeActiveFolderWithServiceRef(...)` con sus eventos `ChangedActiveFolderWithServiceRef`. Estos dos
  siguen siendo `event EventHandler<T>` propios de `Store` (no migrados a `Store.Events`).
- `Settings` (`AppUserSettings`, lo que configura el usuario) y `State` (`AppUserState`, lo que recuerda la
  app), persistidos en dos ficheros (ver "Configuración persistida" más abajo), `Logger` (NLog), helpers de
  scripting (`RunKntSCode`,
  `RunCSCode`, `ExecuteCommand`) para el motor KntScript.
- `Security` (`KntSecurityContext`): cómo ha entrado el usuario de la sesión (`AppUserName`) y su rol en
  cada repositorio vinculado; `AuthenticateRepositoryAsync`, `NotifyAccessDenied`/`AccessDeniedNotifier` y
  `CanRunScripts` (ver "Autenticación y autorización").
- Constructor: `Store(IFactoryViews factoryViews)` — la factory se inyecta aquí, no vía DI.

## Alarmas (`MessagesManagementCtrl`)

`MessagesManagementCtrl` comprueba las alarmas de cada repositorio con su temporizador (`General.AlarmSeconds`) y
`Notes.GetAlarmNotesIdAsync` por tipo de notificación (PostIt, Email, KntScript); las *Application info*, desde la T51, con
`Notes.ConsumeDueAlarmsAsync`, como la Web (`DueNoteIdsAsync`): cada una la recibe un solo consumidor y el `Service` anota las entregadas en el
registro de los trabajos («Alarm notices», con la instalación de `Store.Jobs.Host`, que `Store.AddServiceRef` pone en cada servicio como `JobHost`). Desde la T.2a del motor de trabajos (T11), el
temporizador encola un trabajo `DesktopAlarms` (mesa ligera, de la instalación, `Store.Jobs.RunAsync`) que hace las consultas fuera del hilo
de la UI; al terminar, de vuelta en él, se lanzan los eventos que abren las ventanas. El autoguardado espera mientras tanto, como antes. Comprobarlas las reprograma o
desactiva, así que cada alarma la avisa un solo consumidor, también con la Web (`api/alarms/check`) o el servicio de
correo del `Server` consumiendo a la vez (actualización condicional, ver `CLAUDE.md` raíz). Las de correo
(`KNoteManagementCtrl.SendEmailAlarm`) se envían con la cuenta SMTP de las Opciones y el correo común
`Service/Core/KntAlarmEmail` (el mismo que el `Server`); un usuario sin correo deja el fallo en el comentario. La opción
**"Process Email alarms"** (pestaña Email de las Opciones, `NotificationsConfig.ProcessEmailAlarms`, activada por
defecto, también en un `KNoteData.config` anterior a ella) decide si esta instalación envía las de correo: se desactiva
cuando las envía el `Server` (encendidas en el repositorio, *Background jobs* › *Scheduled* › *Settings ...* de la Web, T40; ver `Server/CLAUDE.md`) y entonces se dejan vencidas para él. Va
en `NotificationsConfig` y no en `EmailConfig`, que el `Server` también lee de su sección `Email`.

## Configuración persistida (`Settings` / `State`)

La configuración vive en `%LocalAppData%\KNote` (`AppUserDataPath`), en **dos ficheros XML** que `Store`
carga/guarda con `LoadConfig`/`SaveConfig` delegando en `Core/AppConfigStorage.cs`:

- `KNoteData.config` ← `Store.Settings` (`AppUserSettings`, en `Model/Config`): lo que **configura el usuario**
  (`General`, `Security`, `Repositories`, `Ai`, `Notifications/Email`, `Connectivity` con `ChatHub`/`MessageBroker`/
  `ServerCOM`). Solo se reescribe cuando los ajustes cambian de verdad (`AppConfigStorage` compara con lo
  último leído/escrito), así que llamar a `SaveConfig()` por un cambio de estado no lo toca.
- `KNoteState.config` ← `Store.State` (`AppUserState`): lo que **la app recuerda sola** (`Session`,
  `ManagementWindow` con `Bounds`/`NotesList`/`Panels`, `AppInfoAlarmsWindow`). Se reescribe en cada
  `SaveConfig()`.

Ambos se leen/escriben con `Core/XmlConfigFile` (guardado atómico vía fichero temporal, deja el anterior como
`.bak` y, si el fichero no se puede leer, carga ese `.bak`).

**El nombre y el id de un repositorio no se guardan aquí**: viven en su base de datos (ver "Identidad de un
repositorio" arriba), así que `RepositoryRef.Name` y `RepositoryId` son `[XmlIgnore]`. Los ficheros anteriores
traían el nombre como `<Alias>`: `RepositoryRef.LegacyAlias` lo lee (da nombre a la base de datos la primera vez
que se abre, ver `KntSchemaUpdater` revisión 5) y lo vuelve a escribir solo mientras el repositorio no se haya
abierto. Igual con las filas del panel de alarmas (`AppInfoAlarmRow.RepositoryAlias`), que
`AppInfoAlarmRowRepositoryMigration` pasa a `RepositoryId` al arrancar. Todo ese código de compatibilidad lleva
el marcador `LEGACY(repository-alias)` (un `grep` lo encuentra entero) y se podrá quitar cuando todas las
instalaciones hayan abierto sus repositorios con esta versión.

**Secretos**: `SmtpPassword` (`Email.Password`), `AiProviderRef.ApiKey`, el token del chat room (`ChatHubConfig.Token`)
y las `ConnectionString` que llevan
`Password=`/`Pwd=` se guardan cifrados con DPAPI (usuario actual) como `dpapi:<base64>`. El cifrado ocurre solo
en la capa de fichero (`AppUserSettingsSecrets` + `ISecretProtector`/`DpapiSecretProtector`); en memoria y en la
UI son texto plano. `Model` no conoce el cifrado (lo comparten `Server` y `Client`). Un valor sin prefijo se lee
como texto plano y se cifra en el siguiente guardado; uno que no se puede descifrar (otro usuario/equipo) se
vacía y se avisa al usuario.

**Añadir un ajuste nuevo**: decide si lo escribe el usuario (→ una sección de `AppUserSettings`) o la app
(→ `AppUserState`), y ponle un valor por defecto en la propia clase: un fichero guardado antes de que existiera
el ajuste debe cargar sin él. Si es un secreto, añádelo a `AppUserSettingsSecrets.Secrets(...)`. Si el diálogo
de Opciones lo edita, añádelo también a `Core/OptionsModel` (`From`/`ApplyTo`). Tests en
`AppConfigStorageTests`/`ConfigSerializationTests`.

**Formato antiguo (V1)**: hasta esta reestructuración todo iba en un único `KNoteData.config` plano (raíz
`<AppConfig>`). `AppConfigStorage.Load` lo detecta por el elemento raíz y lo migra: escribe los dos ficheros
nuevos y deja `KNoteData.config.v1.bak` (copia **sin secretos**). `Model/Config/Legacy/AppConfigV1` es el lector
**congelado** de ese formato (conserva sus nombres con erratas: `Respository`, `Managment`, `Ascendig`) y
`AppConfigMigrator` la conversión: no los renombres ni los elimines mientras haya instalaciones por migrar.
El fixture `ClientWin.Tests/Fixtures/KNoteData.v1.config` (datos sintéticos) cubre esa migración.

## Ejemplo de flujo completo: `NoteEditorCtrl`

```csharp
// Program.cs — composition root
Store appStore = new Store(new FactoryViewsWinForms());
var knoteManagement = new KNoteManagementCtrl(appStore);
knoteManagement.Run();
Application.Run(new ApplicationContext { MainForm = (Form)knoteManagement.View });
```

```csharp
// Controllers/KNoteManagementCtrl.cs — un caso de uso lanza otro
public async Task AddNote(IKntService service)
{
    var noteEditorCtrl = new NoteEditorCtrl(Store);   // construcción manual, sin DI
    await noteEditorCtrl.NewModel(service);
    noteEditorCtrl.Run();                     // → CreateView() → Store.FactoryViews.Registry.Resolve<...>(this)
}                                              //   → new NoteEditorForm(this) → View.ShowView()
```

Dentro de `NoteEditorCtrl.LoadModelById`, el acceso a datos baja por:

```
NoteEditorCtrl (ClientWin)
  → Service.Notes (IKntNoteService)
    → KntNoteService — construye un objeto Command (Service/ServicesCommands)
      → KntNotesGetExtendedAsyncCommand — agregación/lógica de negocio
        → IKntRepository.Notes — contrato de persistencia
          → Repository.Dapper / Repository.EntityFramework
```

`NoteEditorCtrl` también orquesta sub-casos de uso ejecutando otros `Ctrl` como diálogos modales, p. ej.
`EditAttribute()` crea un `NoteAttributeEditorCtrl(Store)`, hace `LoadModel(...)` y `RunModal()`, y lee
`.Model` al volver. Es el patrón habitual para "un caso de uso abre otro": `new SubCtrl(Store)` →
configurar → `RunModal()`/`Run()` → leer resultado por evento o por `.Model`.

## Otras convenciones a tener en cuenta

- **Sin contenedor DI**: todo se construye con `new`, de arriba abajo desde `Program.Main()`. Los nuevos
  controladores siguen el mismo patrón (`new MiCtrl(Store)`).
- **Menús → controlador**: el handler de clic de un menú en el `Form` llama directamente a un método del
  Ctrl propietario (`_ctrl.AddNote()`), sin registro de comandos ni mapeo por atributos.
- **Errores**: la capa de servicio devuelve `Result`/`Result<T>` (`IsValid`, `ErrorMessage`). Los métodos de
  los `Ctrl` normalmente capturan la excepción internamente y llaman a `View.ShowInfo(ex.Message)` en vez
  de propagarla (existe el flag `ThrowKntException` en `CtrlBase` para el caso contrario). **El valor de
  retorno `bool` de `SaveModel`/`DeleteModel`/`LoadModelById` debe reflejar honestamente el resultado**:
  `false` si `Result.IsValid` es `false` o si se capturó una excepción, `true` solo si la operación
  realmente tuvo éxito (Fase 5 del refactor corrigió varios `Ctrl` — `NoteEditorCtrl`, `PostItEditorCtrl`,
  `TaskEditorCtrl`, `MessageEditorCtrl`, `ResourceEditorCtrl`, `FolderEditorCtrl`,
  `NoteAttributeEditorCtrl` — que devolvían `true` incluso tras un fallo mostrado al usuario; el caso más
  grave era `NoteEditorCtrl.DeleteModel`, que ni siquiera mostraba el mensaje de error). Al escribir un
  `Ctrl` nuevo, sigue el patrón ya usado en `NotesSelectorCtrl`/`NoteTypesSelectorCtrl`: `if
  (response.IsValid) { ...; return true; } else { View.ShowInfo(response.ErrorMessage); return false; }`.
- **Async**: todo lo que toca `IKntService` es `async Task`/`async Task<T>`; los handlers de UI son
  `async void`. Para trabajo largo se usan hilos/tasks explícitos (`Store.RunKntSCodeInNewThread`) o
  E/S asíncrona basada en eventos (`InteractiveScriptSession`, para los motores cs/py/js) en vez de
  un patrón `async`/`await` puro — no hay disciplina de `ConfigureAwait`, se depende del
  `SynchronizationContext` de WinForms para volver al hilo de UI.
- **Múltiples servicios/BDs simultáneas**: no asumas un único servicio ambiente — los métodos de
  editor/selector (`NewModel`, `LoadModelById`, `LoadEntities`) reciben explícitamente el `IKntService` a
  usar.
- **Modo embebido**: si el nuevo caso de uso necesita mostrarse tanto en ventana flotante como embebido en
  un panel, hereda de `CtrlViewEmbeddableBase`/`CtrlNoteEditorEmbeddableBase` e implementa
  `IViewEmbeddable` en el `Form` (`PanelView()`, `ConfigureEmbededMode()`, `ConfigureWindowMode()`). Un `Form` que solo
  se usa embebido nunca crea su ventana: su `BeginInvoke`/`Invoke` lanza `InvalidOperationException`. Usa el del control
  que recibe el evento (`checkedListTypes.BeginInvoke(...)` en `RepositoryNoisePolicyForm`) o comprueba `IsHandleCreated`.
- **Escalado (DPI)**: la app es `SystemAware` (`ApplicationHighDpiMode` en el csproj): se maqueta una vez a
  la escala del sistema y Windows reescala la ventana si se mueve a un monitor con otra escala. Se probó
  `PerMonitorV2` y descuadra las vistas embebidas (`TopLevel = false`) al pasar a un monitor de menor escala;
  no lo actives sin rehacer antes esas vistas. El diseñador de VS trabaja siempre a 100 %
  (`ForceDesignerDPIUnaware`), así que todos los formularios tienen `AutoScaleDimensions = 7x15`. Cualquier
  tamaño en píxeles que se asigne **en código** después de `InitializeComponent()` (anchos de columna,
  posiciones, tamaños de ventana) ya no lo escala WinForms: pásalo por `LogicalToDeviceUnits(...)`.
  Pero un control que tiene que caber en otro no se dimensiona así: el formulario se escala por su fuente, que no
  es exactamente la escala de `LogicalToDeviceUnits` (a 200 %, unos 1,86 frente a 2), así que un ancho lógico fijo
  se sale del contenedor (le pasaba al valor de `NoteAttributeEditorForm`, que tapaba la flecha del combo): mídelo
  sobre el contenedor ya escalado (su `ClientSize` y el margen de un control del Designer).
  Igual con lo que se crea en código (las filas de `ReadVarForm`): se coloca midiendo, cuando la ventana ya tiene su escala.
  Una etiqueta sobre una caja, una lista o un combo se alinea con `ControlLayout.AlignTextTo` (su texto, no su borde,
  empieza donde el control: GDI deja un margen antes del texto) y, en una fila de botones alineada a la derecha junto a
  una etiqueta, el panel no puede ser más estrecho que la fila (`Panel1MinSize` del `SplitContainer`, en código: el del
  Designer no se escala; ver `KNoteAIAssistantForm.AlignPromptHeader`).
  Al restaurar la posición guardada de una ventana, pásala por `Utils/WindowPlacement.EnsureVisible(...)`:
  si el usuario cambió de monitor o de escala, puede caer fuera de todas las pantallas actuales (incluso en
  el hueco entre dos monitores). Un botón pegado a la derecha de la caja de texto sobre la que actúa (`...`,
  `X`) se iguala a ella con `Utils/ControlLayout.AlignToTextBox(...)` tras `InitializeComponent()`: el alto
  real de una `TextBox` de una línea lo decide su fuente en tiempo de ejecución, no el Designer. Su ancho y su
  separación con el control de su izquierda son los mismos en toda la app: `ControlLayout.SideButtonWidth`
  (27) y `SideButtonGap` (5), en píxeles lógicos (la referencia es el botón de carpeta del editor de notas);
  en el Designer se escriben esos valores, ajustando el ancho de la caja, y en código se pasan por
  `LogicalToDeviceUnits`. En una pareja `X` + `...` la separación se aplica a los dos botones. Los menús
  contextuales son `Utils/KntContextMenuStrip`, no `ContextMenuStrip`: el de WinForms calcula su margen de
  imagen/check y sus rellenos a 96 PPP y solo los reescala en `PerMonitorV2`, así que a 200 % la barra
  lateral queda más estrecha que la casilla del check. Al añadir uno en el diseñador, cambia su tipo. Las
  barras de herramientas se dejan con su `Padding` y `RenderMode` por defecto (`ManagerRenderMode`, que usa
  `KntToolStripRenderer`), para que todas tengan el mismo alto: un `Padding` vertical extra no las hace más
  altas, aplasta sus botones y su grip.
- **Iconos**: salen de `KntIcons` (`KntIcon` + `SetKntIcon(...)`/`KntIconProvider`), asignados en código
  tras `InitializeComponent()`, nunca como imágenes en el diseñador. Ver `KntIcons/CLAUDE.md`. El icono de la
  aplicación es `Resources/Icons/KNote.ico` (el diseño de siempre, con fotogramas de 16 a 256 px), expuesto por
  `Utils/AppIcon`: `KntForm` lo aplica como icono de ventana en `OnLoad` (`WindowIcon`, que una vista sobrescribe
  si su ventana significa otra cosa, p. ej. `AppInfoAlarmsForm`), así que **no** se asigna `Icon` en el
  diseñador (dejaría una copia del `.ico` en cada `.resx`). La marca de check de los menús tampoco es la de
  WinForms (que copia su bitmap sin escalar y sale recortada a escalados altos): la dibuja
  `Utils/KntToolStripRenderer` con `KntIcon.Check`, fijado como `ToolStripManager.Renderer` en `AppTheme.Apply`.
  Los menús sin imágenes dejan `ImageScalingSize` por defecto (16x16): WinForms dimensiona con él el hueco
  del check, y uno mayor lo descentra.
- **Modo oscuro** (`Utils/AppTheme`, ajuste `General.ColorMode`: `Light`/`Dark`/`System`): lo pinta el propio
  WinForms (`Application.SetColorMode`), pero solo en las ventanas creadas después de fijarlo; cambiarlo con
  ventanas abiertas las deja a medio pintar. Por eso se aplica una vez al arrancar (`Program.Main`, tras
  cargar la configuración) y cambiarlo pide reiniciar (`Store.RestartRequested`). Lo que WinForms no resuelve
  se adapta en un único punto: iconos (`KntIcons`), listas sin cuadrícula (`ListViewStyle`), la rejilla de
  notas (`DataGridViewStyle`, con cabeceras planas y su propio glifo de ordenación) y el visor Markdown
  (`KNoteWebViewStyle.css` con `prefers-color-scheme`, que `KntEditView` fija según el modo de la app).
  Dos valores por defecto del diseñador se pintan en oscuro como marcos blancos gruesos: el borde `Fixed3D`
  (TextBox, ListBox, ListView, TreeView...) y `TabPage.UseVisualStyleBackColor = true`; y un combo
  `DropDownList` con `FlatStyle.Standard` deja claros el texto seleccionado y la flecha (pasa a `Flat`); WinForms
  pinta el borde y la flecha del combo plano encima del nativo y al cambiar de ancho solo repinta lo nuevo, así que
  `AdjustControls` lo invalida en `SizeChanged`: si no, un combo anclado o acoplado dejaba la flecha vieja a media caja.
  `KntForm.OnLoad` los corrige en todos sus controles (`AppTheme.AdjustControlsForDarkMode`); los que se añaden después del
  `Load` (p. ej. los paneles embebidos vía `PanelView()` en `KNoteManagementForm.LinkComponents`, cuyas
  vistas nunca se cargan) necesitan llamarlo otra vez tras añadirlos. Al pasar un TextBox de una línea a
  `FixedSingle` lo encoge 1 px por arriba y por abajo (si no, el texto queda 1 px alto), y los botones
  igualados con `AlignToTextBox` lo siguen. Un `TabControl` cuyo contenido llega al borde con su propia
  scrollbar (el árbol de carpetas) usa `Utils/FlushTabControl`: en oscuro el margen interior entre páginas
  y marco se ve como un hueco junto a la scrollbar.
  Un `ListView` desactivado (`Enabled = false`) se pinta en oscuro con fondo blanco y sin sus elementos: para
  impedir usarlo un rato (p. ej. la lista de sesiones de `KNoteAIAssistantForm` mientras llega una respuesta),
  déjalo activo e ignora la acción.
  En las vistas, usa `SystemColors.*` en vez de colores fijos (`Color.White`...): los fijos no cambian en
  oscuro. Los informes y su previsualización se quedan siempre en claro (son para imprimir).
- **Ruta de una carpeta** (`Store.GetKNoteFolerPath`): la calcula `Service` (`Folders.GetPathAsync`), la misma que
  muestra el editor de notas de la Web.
- **HTML de las notas**: lo escriben los usuarios (en un repositorio compartido, otros), así que se muestra
  saneado con las mismas reglas que la Web (`KntHtmlSanitizer` de `Service`): `Service.Notes.UtilMarkdownToHtml`
  ya lo devuelve saneado (vistas WebView2 de `NoteEditorForm`/`PostItEditorForm`, informes) y el editor HTML
  (`HtmlEditorControl`, motor de Internet Explorer en modo IE7: sin `rgba()`, por eso el saneador escribe los
  colores como `#rrggbb`) recibe `Service.Notes.UtilSanitizeHtml(...)`. Además esas vistas no ejecutan scripts
  (`KntEditView.ContentScriptsEnabled = false`, solo para el HTML mostrado con `ShowNavigationContent`; una URL
  navegada sí los ejecuta). El chat de IA (`AiChatHtml`) y el chat room (`ChatRoomHtml`) tienen su propia página
  con scripts y escapan el HTML.
- **Citas `#123`**: las vistas WebView2 de la nota, de sus tareas, del post-it y las respuestas del asistente pasan el
  HTML por `NoteCitationLinker.LinkForDesktop` (enlaces `knt-note:123`) y `KntEditView.LinkHandler` para la navegación:
  `Core/NoteCitations` abre el editor de la nota fuera del callback del WebView2 (la página del asistente deja pasar ese
  esquema en su script). **No** se aplica al editor HTML: el enlace acabaría guardado en la nota.
  La excepción son los **diagramas Mermaid** (`KntEditView.RenderDiagrams`, activo en las vistas de la nota, de su
  tarea y del post-it): solo si el HTML tiene `class="mermaid"`, esa navegación activa los scripts y la página
  (`KntEditViewControl/KntDiagrams.Page`) empieza con una CSP `script-src https://knote.diagrams/` y acaba con
  `mermaid.min.js` y `kntMermaid.js` (`data-knt-render`: dibuja solo, la CSP no permite scripts en línea), servidos
  desde el host virtual `knote.diagrams` (`KntEditView.DiagramsScriptsFolder`, fijado en `Program.cs` a
  `Resources\mermaid`). Sin diagramas no cambia nada. Se descartó dejar los scripts desactivados e inyectar Mermaid
  con `ExecuteScriptAsync`: su DOMPurify usa una política Trusted Types, cuyo callback Chromium no ejecuta en una
  página sin scripts.
  Al pasar una nota HTML a Markdown (`Service.Notes.UtilHtmlToMarkdown`, ReverseMarkdown) los colores y fuentes
  dados con `style` (`span`, `p`, `div`..., típicos del texto pegado) se pasan antes a un `<font style>`
  (`Service/Core/KntHtmlStylesForMarkdown`), que el conversor conserva tal cual; si no, se perderían.

## Autenticación y autorización

Dos niveles, al estilo de ASP.NET Core (`[Authorize]` en controladoras y acciones), sin guardas escritas a
mano en los métodos:

- **Casos de uso → controladoras.** La clase del `Ctrl` de nivel superior declara su rol mínimo con
  `[KntAuthorize(rol, ámbito)]` (`Model/KntAuthorization.cs`). `CtrlBase.CheckPreconditions()` (lo llama
  `Run()`/`RunModal()`) lo comprueba con `CheckAccess()`: si el usuario no llega, avisa con
  `Store.NotifyAccessDenied` (el `MessageBox` lo conecta `Program` en `Store.AccessDeniedNotifier`; es `null`
  fuera de la app, p. ej. en tests), finaliza la controladora y deja `PreconditionsMet = false`, así que
  `CtrlViewBase` **ni crea la vista**. `RequiredAuthorization` es virtual (`RepositoryEditorCtrl` lo decide
  por `EditorMode`) y `AuthorizationResource` dice contra qué repositorio se mira el rol (en
  `CtrlEditorBase`, su `Service`; sin repositorio se usa el rol de aplicación). `IsAuthorized()` hace la
  misma comprobación sin avisar, para lo que arranca solo. Un caso de uso que no arranca por `Run()`
  (`NotesListCsvExportCtrl.ExportAsync`, `ReportPreviewCtrl.ShowAsync`) llama a `CheckAccess()` al empezar,
  antes de pedir nada al usuario o de construir el informe. Los `Ctrl` que heredan de `CtrlBase` y muestran
  su vista aparte (`KntChatCtrl`, `KNoteAIAssistantCtrl`, `KntServerCOMCtrl`, `KntLabCtrl`) no la muestran si
  `!PreconditionsMet`.
- **Sin atributo = sin requisito**: así se marcan los `Ctrl` *incluidos* en otro caso de uso (selectores,
  pestañas del editor de repositorio, editores de tareas/recursos/mensajes de una nota...) — decide el que
  los incluye. `KNoteManagementCtrl` (el hub) tampoco lleva atributo: cada caso de uso que lanza decide.
- **Operaciones → comandos del Service.** Lo más fino (guardar, borrar, mover...) lo autoriza la capa
  Service en cada comando (ver el `CLAUDE.md` raíz). Un resultado denegado llega con `Result.NotAuthorized`:
  `CtrlViewBase.ShowResultError(result)` lo avisa igual que una controladora denegada (sin crear la vista) y
  `KntNotAuthorizedException.ThrowIfNotAuthorized(result)` corta un lote (`HeavyProcessCtrl`) en la primera
  denegación.
- **Roles** (`EnumRoles`, jerárquicos: `Guest < Staff < ProjectManager < Admin`; `KntRoles` lee
  `User.RoleDefinition`). Son **por repositorio**; el rol de aplicación es el más alto entre los
  repositorios vinculados (Guest como mínimo). Viven en `Store.Security` (`Core/KntSecurityContext.cs`):
  modo de acceso de la sesión, contraseña en memoria (nunca persistida), rol por repositorio (clave
  `IKntService.IdServiceRef`) e `IsAuthorized(requisito | tipo, service)` — el tipo puede ser un `Ctrl` o un
  comando del Service (así `NoteEditorCtrl.ConsultMode` usa el rol de `KntNotesSaveExtendedAsyncCommand` sin
  repetirlo).
- **Acceso** (`Program.SignInAsync`/`LinkRepositoriesAsync`): con `Settings.Security.AuthenticationMode =
  Credentials`, `LoginCtrl` pide usuario y contraseña (que solo inician la sesión); cada repositorio pasa por
  `Store.AuthenticateRepositoryAsync(service)` antes de vincularse — registrado (y, con credenciales, con la
  misma contraseña), registro ofrecido si no existe (`UserRegisterCtrl`, rol decidido por
  `Users.RegisterAsync`), o no vinculado en esta sesión. Tras gestionar un repositorio,
  `Store.RefreshRepositoryRoleAsync`.
- **Excepciones conscientes**, cada una en un único punto: ejecutar código exige ProjectManager de
  aplicación (`Store.CanRunScripts`/`CheckCanRunScripts`, en todos los `Run*`/`ExecuteCommand` de `Store` y en
  los KNote assistants del catálogo, que crean su propio motor KntScript); lo que arranca solo se salta en
  silencio (`MessagesManagementCtrl.RepositoriesAuthorizedFor`, panel AppInfo y chat al arrancar, alarmas de
  script); `NoteEditorCtrl.ConsultMode` (abrir para leer, sin autoguardado).
- **Las vistas no saben nada de seguridad**: todos los menús siguen habilitados y el aviso sale al usarlos.
  La barra de estado solo pinta los textos que prepara `KNoteManagementCtrl` (`SessionUserInfo`/
  `SessionUserDetail`).
- **Cuenta del usuario** (**Tools → User**, y doble clic en el usuario de la barra de estado): `UserProfileCtrl` y
  `ChangePasswordCtrl` (`[KntAuthorize(Guest, Application)]`). El usuario existe una vez en cada repositorio: el
  perfil se muestra como está en el activo y se guarda, por defecto, en todos; la contraseña cambia en todos (con
  credenciales, la misma tiene que abrirlos todos) y `Store.Security.PasswordChanged` la actualiza en la sesión.
  `Core/RepositoriesOperation<T>` hace la operación repositorio a repositorio y recoge dónde falló, sin parar en el
  primero. El login (`LoginCtrl.ForgotPasswordHelp`) explica quién puede poner una contraseña nueva: aquí no hay
  correo desde el que enviar un enlace. El tooltip del usuario en la barra de estado lo muestra
  `Utils/ToolStripItemToolTip` encima del elemento: el de la propia barra sale bajo el cursor y, abajo de la
  pantalla, parpadeaba.
- **Caso de uso nuevo**: decide si es de nivel superior (atributo) o incluido (sin atributo) y añádelo a la
  matriz de `ClientWin.Tests/ControllerAuthorizationMatrixTests` (falla hasta que lo hagas). Un comando nuevo
  del Service, igual con `Tests/ServiceTests/CommandAuthorizationMatrixTests`.

Esta autorización la aplica la aplicación: quien tenga la cadena de conexión de una BD no queda limitado por
ella.

## Informes imprimibles y exportación (`KNote.Reports` + `Core/Reports`)

Los informes son **HTML + CSS** que se muestran en una ventana de previsualización con WebView2, desde la que
se imprimen (diálogo de impresión de Chromium, con su propia vista previa y "Guardar como PDF") o se guardan
como PDF (`PrintToPdfAsync`). No hay `PrintDocument`/GDI+ ni librerías de PDF.

Los generadores y su carga de datos son **comunes con la Web** y viven en el proyecto `Reports/`
(`KNote.Reports`, → `Service`, `Model`): `ReportDocument`, `ReportHtml` y sus CSS, `NotesListReport`,
`NoteDetailReport`/`NoteDetailReportData`, `NotesBook`, `NotesListCsv`, `NotesListSnapshot`, `NotesListContext`,
`ReportFileName` y `TraceNoteRows`. En `ClientWin/Core/Reports` queda solo lo de ClientWin:
`ClientWinReportResources` (`IReportResources`: recursos e imágenes a través del host virtual de WebView2) y
`PdfNamedDestinations`. Sus tests siguen en `ClientWin.Tests`.

- **Modelo y renderizado (lógica pura, testeada en `ClientWin.Tests`)**: un generador construye un
  `ReportDocument` (título, cabecera, metadatos, cuerpo HTML, `Orientation`, `Layout` `Report`/`Book`,
  `ResolvePageReferences`) y `ReportHtml.Render` lo convierte en la página completa: hoja de estilo
  incrustada (`Reports/Resources/KNoteReport.css` o `KNoteBook.css`, `EmbeddedResource` con `LogicalName` en
  el csproj de `KNote.Reports`), `@page` (A4, orientación, cabecera de página y numeración con cajas de margen) y, en los
  informes, la banda de cabecera. Generadores existentes: `NotesListReport` (lista, horizontal),
  `NoteDetailReport` + `NoteDetailReportData` (detalle de nota, vertical), `NotesBook` (lista como libro),
  y `NotesListCsv` (exportación CSV, sin previsualización). `ReportFileName` propone nombres de fichero y la
  carpeta inicial de los diálogos (`AppUserState.Reports.LastExportFolder`, compartida por PDF y CSV).
- **Datos de la lista de notas "tal como se ve"**: el orden, las columnas visibles (vista compacta,
  `HiddenColumns`) y el filtro de texto en memoria **solo existen en la vista**, así que
  `NotesSelectorForm` los entrega como `NotesListSnapshot` (`INotesListSnapshotProvider`, combinada en
  `IViewNotesSelector`; textos de celda tal como los formatea el grid y `NoteIds` en orden). El origen de la
  lista (carpeta, búsqueda o filtro, con nombres resueltos) es `NotesListContext`, construido por
  `KNoteManagementCtrl.GetNotesListContextAsync` (los criterios de un filtro, con
  `NotesListContext.DescribeFilterCriteriaAsync`). Las descripciones se convierten a HTML con
  `NoteDetailReportData.RenderDescription` (mismas reglas que el editor; los recursos se apuntan al host
  virtual `KntConst.VirtualHostNameToFolderMapping` con `ClientWinReportResources`). Las trazas se resuelven
  con `TraceNoteRows` (compartido con `NoteEditorForm`).
- **Previsualización**: `ReportPreviewCtrl.ShowAsync(Store, service, buildReport, resourcesRootPath)` abre
  `ReportPreviewForm`: comprueba primero el rol (Staff en el repositorio `service`) y solo después llama a
  `buildReport`. **Un informe nuevo no necesita vista ni Ctrl nuevos**: generador puro en `KNote.Reports`
  (con tests) + llamada a `ReportPreviewCtrl.ShowAsync` desde el Ctrl del caso de uso. La exportación CSV
  es su propio caso de uso, `NotesListCsvExportCtrl` (sin ventana: `IViewFileExport`/`FileExportForm` solo
  aportan el diálogo de guardar). Todo texto del usuario va por
  `ReportHtml.Encode`; el que acaba en una caja de margen (`content: "..."`), por `ReportHtml.CssString`
  (escapa también `<`/`>`: va dentro de `<style>`).

Particularidades de WebView2/Chromium que motivan el diseño de `ReportPreviewForm` (no las deshagas):

- **Nada modal tras un `await` de WebView2.** La continuación de `await PrintToPdfAsync(...)`,
  `EnsureCoreWebView2Async(...)`, etc. se ejecuta **en línea dentro de la devolución de llamada de
  WebView2**; un `MessageBox` ahí abre un bucle de mensajes anidado que WebView2 no admite y el proceso
  muere sin excepción .NET (fail-fast `0x80000003` en `EmbeddedBrowserWebView.dll`). Antes de cualquier
  diálogo, `await LeaveWebView2CallbackAsync()` (un `Task.Yield()` que encola el resto en el contexto de
  WinForms).
- **`DefaultBackgroundColor` blanco**: el motor de impresión pinta los márgenes de página del PDF con ese
  color, no con el fondo del documento (con gris salían bordes grises). El gris de "escritorio" de la
  previsualización lo pone el CSS (`@media screen`).
- **HTML servido desde memoria** (`WebResourceRequested` sobre `https://knote.report/`), no
  `NavigateToString` (límite de 2 MB). Scripts de página desactivados (las descripciones las escribe el
  usuario); los enlaces solo se abren fuera si son http/https/mailto.
- **Números de página de un índice**: Chromium soporta cajas de margen (`@top-right`, `counter(page)`,
  `counter(pages)`) y páginas con nombre (`page: front`), pero **no** `target-counter()`. Por eso un
  informe con `ResolvePageReferences` se pagina en dos pasadas: se imprime a un PDF en memoria
  (`PrintToPdfStreamAsync`), `PdfNamedDestinations` lee de él en qué página quedó cada destino de enlace
  interno (`<a href="#id">` → elemento con ese `id`) y `ReportHtml.FillPageReferences` rellena los
  marcadores `ReportHtml.PageReference(id)` antes de mostrar la versión final. Los marcadores tienen ancho
  fijo para que rellenarlos no cambie la paginación.

## Chat room (`KntChatCtrl`, `KntChatForm`)

El chat room es el del `Server` (hub SignalR, ver `Server/CLAUDE.md` y `Model/Dto/ChatRoomHubContract`), no el de
un repositorio de `ClientWin`: los hilos viven en la base de datos del servidor.

- **Identidad en el servidor**: `ClientWin` no tiene cuenta en el `Server`. En Opciones, pestaña **Chat room**, el
  usuario se identifica una vez (`ChatRoomServer.SignInAsync`: `api/users/login` junto al hub, que se deduce de la
  URL del hub con `ChatRoomServer.BaseUrl`) y se comprueba la conexión (`TestConnectionAsync`). **Un `Server` puede tener
  varios repositorios, cada uno con su chat room**, y un token es de uno: `SignInAsync` entra en todos donde valen las
  credenciales (con varios, el login devuelve la lista y vuelve a entrar en cada uno con su `RepositoryId`) y guarda
  `ChatHubConfig.Repositories` (`RepositoryId`, `Name`, `Token`: secreto DPAPI, uno por repositorio) y `UserName`; la
  contraseña no. El chat conectado es el de `ChatHubConfig.RepositoryId` (`Current()`; si ya no está, el primero) y
  `ChatHubConfig.Token` es el suyo. Los tokens pertenecen al servidor de la URL: cambiarla los olvida
  (`OptionsEditorForm.ControlsToModel`). Un token de antes del multirepositorio ya no vale (el fichero antiguo con
  `<Token>` se lee sin él): hay que volver a entrar desde Opciones.
- **Repositorio del chat**: el combo "Chat room of the repository" de la ventana (`KntChatForm.comboRepositories`, encima
  de los hilos; habilitado con más de uno) llama a `KntChatCtrl.SelectRepositoryAsync`: guarda la elección
  (`SaveSettings`, que los tests sustituyen porque `Store.SaveConfig` escribe los ficheros reales), deja la conexión del
  otro chat (sin su manejador `Closed`, para que no se reconecte), olvida sus hilos y se conecta con el token del
  elegido, sin pedir contraseña. **Un chat conectado cada vez**: solo se avisa de sus mensajes, como en la Web. El título
  y la barra de estado dicen el repositorio. Son repositorios del `Server`, no los enlazados en ClientWin. `ChatHubConfig.UserName` es el usuario del chat
  (no `Store.AppUserName`): decide qué mensajes son "propios".
- **`KntChatCtrl`** (Staff, de aplicación) habla con el hub a través de `Core/IChatRoomConnection`
  (`ChatRoomConnection` = `HubConnection` con `AccessTokenProvider` y `WithAutomaticReconnect`; `ConnectionFactory`
  es `internal` para los tests). Mismo comportamiento que la Web (`Client/AppStoreService/ChatRoomHub`): sigue los
  hilos en los que participa el usuario y los que abre, los vuelve a suscribir al reconectar, cuenta los no leídos
  y reordena la lista por actividad. Los callbacks del hub llegan en hilos del pool y se pasan al hilo de UI
  (`UiContext`). Llama a la vista solo si ya existe (`IViewChatRoom`: `RefreshThreads`, `RefreshConversation`,
  `AppendMessage`, `RefreshOnlineUsers`, `RefreshConnectionState`): un script no la tiene. `KNoteManagementCtrl` lo
  arranca oculto al iniciar la app y muestra la vista con `ReceiveMessage` (mensaje de otro usuario). KntScript:
  `SendMessage` sin hilo mostrado escribe en el hilo `General`. Fallos de conexión como antes: al arrancar,
  `ChatHubAutoConnectDisabled` y aviso no bloqueante; un 401/403 es `NotAuthorized` ("sign in again from Options").
- **Imágenes**: `SendImageAsync(nombre, bytes)` valida tipo y tamaño, las sube con
  `ChatRoomServer.UploadImageAsync` (REST, no el hub; `ImageUploader` es `internal` para los tests) y envía su
  Markdown como mensaje. La vista las acepta con Ctrl+V (imagen del portapapeles o ficheros copiados), soltadas
  sobre la caja del mensaje o con **Image ...**; en la conversación el soltar está desactivado
  (`WebViewControl.AllowExternalDrop = false`), porque WebView2 la sustituiría por el fichero.
- **`KntChatForm`**, maquetada como `KNoteAIAssistantForm`: conversación (WebView2, `Views/ChatRoomWebRenderer` +
  `Core/ChatRoomHtml`, pura y testeada: carga la página del hilo una vez y añade cada mensaje por script; baja al
  final con cada mensaje y al cargarse sus imágenes) sobre la caja del mensaje (Enter envía, Mayús+Enter nueva
  línea), hilos a la derecha (25 % la primera vez) y barra de estado. La página lleva un `<base href>` del servidor:
  con `MountResourceContainerOnStartup` las URLs de las imágenes pueden ser relativas. Enlaces e imágenes pulsadas
  se abren en el navegador. Ventana y paneles en `AppUserState.ChatRoomWindow`.
- **Comprobar la ventana sin la app**: un WinExe de pruebas que referencie `ClientWin.csproj` puede abrir
  `KntChatCtrl`/`KntChatForm` contra un `Server` de pruebas y capturarla con `PrintWindow(..., PW_RENDERFULLCONTENT)`
  (WebView2 incluido). Termínalo con `Environment.Exit`: `Store.SaveConfig()` escribe siempre en
  `%LocalAppData%\KNote`, así que cerrar la ventana como un usuario sobrescribiría la configuración real.

## KNote Atlas: contexto de la IA

Etapa 1 (lógica en `Service`, ver «Contexto de la IA» en el `CLAUDE.md` raíz). **Tools › KNote Atlas** (debajo de «AI
Assistant»): una sola ventana no modal, `AtlasCtrl` (`[KntAuthorize(Guest)]`) y `AtlasForm`, con **todo lo de la IA del
repositorio** (4.3b): una lista a la izquierda (`EnumAtlasSection`, `ListBox` dibujado a mano: un `TabControl` vertical
gira el texto) con *Repository models*, *AI personalization*, *Semantic index*, *Process pending resources* y *Noise policy*. Las tres del
Admin son las vistas incrustadas de `AtlasCtrl.ModelsCtrl`, `SemanticIndexCtrl` y `ResourcesCtrl` (ver «KNote Atlas:
búsqueda por significado»); solo se cargan para quien puede usarlas (`IsAvailable`, el rol de su comando) y las demás se
ven en gris con quién puede (`WhoCanUse`, en el `ToolTip`). Los modelos sin guardar se preguntan antes de cambiar de
repositorio o cerrar. Empieza en *AI personalization*: las pestañas «Repository profile», «Glossary», «Task instructions» y
«What the AI receives» (la tarea, un texto de prueba y el mensaje montado; un Guest no lo ve). *Noise policy* (etapa 2, 2.2) es para
todos: `AtlasCtrl.NoisePolicyCtrl` (`RepositoryNoisePolicyCtrl`, incluido, `IViewNoisePolicy`, `Views/RepositoryNoisePolicyForm`): los
tipos en un `CheckedListBox`, las carpetas con su ruta, «Add folder...» (`FoldersSelectorCtrl` modal; `ChooseFolder` es `internal` para
los tests) y «Remove», el recuento de la política sin guardar en cada cambio (el último gana) y con «Count again», y «Save policy», solo si el rol del comando
lo permite (`CanSave`; si no, la ve con un aviso). Sus cambios sin guardar se preguntan, como los modelos, antes de cambiar de
repositorio o cerrar, y releer la ventana tras guardar una nota en el editor no los pierde. Tests en `RepositoryNoisePolicyCtrlTests`.
*Period summary* (2.3b, D19, Staff: `IsAvailable` por `KntSummaryPrepareSelectionAsyncCommand`; en gris dice el rol, `AtlasCtrl.RoleText`):
`AtlasCtrl.PeriodSummaryCtrl` (`RepositoryPeriodSummaryCtrl`, incluido, `IViewPeriodSummary`, `Views/RepositoryPeriodSummaryForm`), por
ahora solo los campos de la selección (Desde / Hasta con «From the beginning», carpeta con su ruta y `FoldersSelectorCtrl`, palabras
clave y «Talks about…» solo con `Store.CanSearchByMeaningAsync`), el enlace a «Note relevance» (`RelevanceNoteText`,
`OpenRelevanceNoteAsync`: el editor de siempre; un Staff no puede guardarla), el recuento (la selección se pide otra vez en cada cambio, gana la
última; los textos al salir o con Enter) y «Review selection...», que abre `ReviewSelectionCtrl` (incluido, modal, `IViewReviewSelection`,
`Views/ReviewSelectionForm`: una pestaña por lista con un `ListView` con casillas; doble clic abre la nota en el editor; «Accept» guarda
las casillas cambiadas y, si guardó algo, la sección vuelve a pedir la selección). `ChooseFolder` y `RunReview` son `internal` para los
tests. «Classify doubtful notes with AI...» (2.4b, `RepositoryPeriodSummaryCtrl.ClassifyAsync`): confirma con el modelo de
`Store.GetPhotoDescriberAsync` (el LLM recomendado del repositorio), pide los lotes uno a uno con `AiNoteClassifier` sobre el `Service`
del repositorio de la ventana, con su progreso en la sección y «Cancel» (`CancelClassification`, entre lotes y en la llamada en curso),
dice cómo fue y vuelve a pedir la selección; `ChooseModel` y `CreateChatClient` son `internal` para los tests. **El resumen** (2.5b):
asunto, palabras, idioma, modelo (`Provider` nulo = «The
repository's recommended model», que se resuelve al estimar o generar con `Store.GetPhotoDescriberAsync`) y «Concept attributes» (un
`CheckedListBox` con `ConceptChoices`, `PeriodConceptRules.Choices` de los atributos del repositorio leídos al cargar la sección, que se ven
como «Tipo de nota · Atributo»; si no se pueden leer, ninguno; los elegidos, `ConceptAttributeIds`). **Todos los campos** (selección y
resumen) se guardan en cada cambio (`Remember`, en memoria) en `AppUserState.Session.PeriodSummaries` por repositorio y usuario
(`Store.AppUserName`), se escriben a disco con `SaveSettings` al estimar, generar, cambiar de repositorio o cerrar la sección (y la app al
salir) y vuelven al cargar el repositorio (`ApplyParametersAsync`: la carpeta y el modelo, si siguen existiendo; sin ellos, el idioma de la
versión anterior, `PeriodSummaryLanguages`, que ya solo se lee); «Estimate» (`AiDocumentProcessor.EstimateAsync`), «Generate» (`Store.DocumentProcessing.Start` con `Kind = PeriodSummary`, en la cola
de la mesa `Ai` tras los que haya; la sección sigue `FindPeriod`, T.3a), su progreso (`DocumentProcessingProgressChanged` de su ejecución), «Cancel» (solo la suya) y «Open the note»; cada campo pasa al
`Ctrl` al cambiar (un refresco de la vista no lo pisa) y el panel tiene scroll. Lo que hay debajo de los campos de la selección se coloca
en código (`RepositoryPeriodSummaryForm.LayoutSections`, en cada refresco y al cambiar de tamaño): cada parte mide lo que su texto y las
vacías u ocultas (las dudosas, la estimación, el progreso) no dejan hueco; qué se ve lo decide el estado del `Ctrl`, no `Visible`, que es
`false` mientras la sección no está en pantalla. La fila «Cancel» / «Estimate» / «Generate» no va anclada: se pone a la derecha del ancho
útil del panel (`ClientSize`, con el margen de la izquierda) y se recoloca con `ClientSizeChanged` (la barra de scroll cambia el ancho sin
cambiar el tamaño del panel, así que `Resize` no salta); si al colocarla cambia el ancho, `LayoutSections` repite con el nuevo. Anclada a
la derecha, «Generate» quedaba en parte bajo la barra al aparecer esta. Las columnas de «Concept attributes» miden lo que el texto más largo. `SaveSettings` es `internal` para los tests. Tests en
`RepositoryPeriodSummaryCtrlTests`, `RepositoryPeriodSummaryCtrlClassifyTests`, `RepositoryPeriodSummaryCtrlSummaryTests` y `AtlasCtrlTests`. Empieza en el repositorio activo y la lista de arriba elige otro entre los
enlazados: el asistente tiene el suyo. `LoadAsync` lee las cuatro partes y descarta la respuesta si entretanto se eligió
otro repositorio. Los botones se activan según el rol del comando (`Store.Security.IsAuthorized`); «Open in the editor»
abre el `NoteEditorCtrl` de siempre y la ventana se refresca con su `SavedEntity` (el editor puede seguir abierto después
de cerrarla: entonces no hace nada). `Views/AiPromptViewForm` (texto de solo lectura) es «See KNote's» y, en el asistente,
**View › What the AI receives**. Una parte nueva de KNote Atlas (etapas 2 y 3) es otra sección de la lista; si tiene lógica
propia, un `Ctrl` incrustado como las del Admin. Tests en `AtlasCtrlTests`.

**El asistente** (`KNoteAIAssistantCtrl`): antes de cada turno monta el mensaje de sistema con `AiAssistantContext`
(`KNote.Ai`) y el `ServiceRef` de la conversación (`LastSystemPrompt`). `RootSystemChat` es solo la capa de
instrucciones (D6): con su valor de serie (`KntConst.DefaultRootSystemChat`) van las de KNote; con el `System` de un
`@Prompt` del catálogo o el que fija un script (también el motor «ln»), sustituyen solo esas, y las reglas fijas, el
perfil y el glosario se mantienen. Sin repositorio o si falla, van las reglas y las instrucciones de serie. La búsqueda en
Internet es `WebSearch` (apagada en `RestartAIAssistant` y al abrir una sesión; `RunTurnAsync` añade `AiWebSearch.ToolsFor` y sus
reglas); en `KNoteAIAssistantForm`, el botón **Internet** (`_buttonWebSearch`, creado en código junto a **Attach**, solo con
`SupportsWebSearch`) y el aviso `_webSearchNotice`. Los enlaces a Internet de las respuestas llevan ↗ (`KNoteAIChat.css`) y se abren
en el navegador (`AiChatWebRenderer`).

## KNote Atlas: búsqueda por significado

Etapa 0 de KNote Atlas (la lógica está en `Service`, ver «Índice semántico» en el `CLAUDE.md` raíz). Los textos del
estado, del progreso y de las preguntas son los de `Model/Core/SemanticIndexTexts`, comunes con la Web.

- **Proveedores de IA** (`AiProviderEditorCtrl` y su vista, **Tools → Manage AI providers**): «Kind» (chat o embeddings,
  `AiProviderRef.Kind`), «Context size» (solo el chat de Ollama) y «Test» para los dos tipos (`AiProviderTester` de
  `KNote.Ai`). Las listas de modelos de chat (asistente, `KntServerCOM`) solo usan los de tipo `Chat`. El generador de
  embeddings de la app es `Store.EmbeddingGenerators` (`AiEmbeddingGenerators` sobre `Settings.Ai.Providers`, leídos
  cada vez), que `Store.AddServiceRef` pone en cada servicio.
- **Ventana KNote Atlas** (`AtlasCtrl`, ver «KNote Atlas: contexto de la IA»; hasta la 4.3, pestañas del editor de
  repositorio), secciones del Admin: **Repository models** (`RepositoryAiModelsCtrl`, editor incluido, sin
  `[KntAuthorize]`: los modelos del repositorio con sus avisos y su propio «Save models»; con cambios sin guardar, la
  ventana pregunta antes de cambiar de repositorio o cerrarse), **Semantic index** (`RepositorySemanticIndexCtrl`,
  incluido: estado, «Create index» / «Update now», «Rebuild», «Cancel run», progreso con errores, índices de otros
  modelos con «Remove index») y **Process pending resources** (`RepositoryResourcesCtrl`, incluido, etapa 4: el lote con
  `Store.ResourceProcessing`). Desde la T.2b los tres trabajos de KNote Atlas de la app son trabajos de la mesa `Ai` del motor: uno de
  cada tipo a la vez, y uno lanzado mientras corre otro de otro tipo **espera en la cola** (fase `Queued` hasta su turno; `DesktopJobs.AiLaneBusy`)
  en lugar de rechazarse (antes, `Store.AtlasJobRunning`, ya quitado). Guardar los modelos
  vuelve a leer el estado del índice.
- **El motor de trabajos de la app** (`Core/DesktopJobs`, `Store.Jobs`; ver «Trabajos en segundo plano» en el `CLAUDE.md` raíz): creado
  con el `Store`, arrancado tras enlazar los repositorios (`Program`, en el hilo de la UI: sus eventos vuelven a él como `JobChanged` en
  `Store.Events`) y parado al cerrar la app (`Store.StopJobs`, 10 s como mucho). `DesktopJobHost` da los repositorios enlazados (leídos en cada
  tic), el servicio de su `ServiceRef` (nunca se cierra) y un id de instalación estable (el equipo, el usuario y la carpeta de la app). Registra
  `HistoryPurgeJob` (al abrir cada repositorio y a las 03:00: **`ServiceRef` ya no vacía la papelera al construirse**, T4) y, como
  `KntDelegateJob` que ejecuta una función, los tres trabajos de KNote Atlas (mesa `Ai`) y las alarmas (mesa ligera). `RunOwnAsync` es lo de
  cada ventana: su ejecución de siempre, con su propia cancelación (que el motor también cancela) y su aviso si se canceló en cola. `run` recibe con qué pasar su progreso al motor (`AtlasJobProgress`, el panel), y `automatic` la encola como de KNote: la puesta al día del índice que el resumen o los recursos lanzan al acabar (`SemanticIndexJob.Start(..., cause)`).
  **T.2b**: registra también `IndexRefreshJob`, que pide la búsqueda (`Store.IndexRefresher`, un `DesktopIndexRefresher` que `Store.AddServiceRef`
  pone en cada servicio: encola la puesta al día del repositorio con el usuario de la app, J6). **El panel «Background jobs»** (*Tools* ›
  «Background jobs ...», debajo de «KNote Atlas», y el indicador de la barra de estado, `IViewKNoteManagement.ShowJobsIndicator`, que lo abre con
  un clic): `BackgroundJobsCtrl` (`[KntAuthorize(Guest, Application)]`, una ventana no modal que `KNoteManagementCtrl.ShowBackgroundJobs` vuelve a
  mostrar si está abierta) y `Views/BackgroundJobsForm` (en código): la pestaña *Now* (T16), leída otra vez del motor en cada `JobChanged`, con
  «Cancel» (quien lo pidió, `Store.AppUserName`; un Admin del repositorio del trabajo o, uno de la instalación, de la app). El indicador
  (`KNoteManagementCtrl.RefreshJobsIndicator`) cuenta con `JobPanelRules.Running` en cada `JobChanged` y vuelve a mirar con un temporizador cuando
  el primero que aún no cuenta llega a los 2 s (T15: el tic de las alarmas no lo hace parpadear). Las columnas de *Now* y *Scheduled* se ajustan a sus textos
  (`ListViewColumnResizer.FitToContent`: cabecera y celdas medidas con la fuente de la lista, cada una como mucho el 30 %, la principal el resto; no
  encogen mientras la ventana está abierta, para que no salten con cada cambio de un trabajo). Sus tres listas son `Utils/KntListView` (3a.2): WinForms
  falla (`ListViewSubItemCollection[-1]` en el hit test de accesibilidad de `WmMouseDown`) si la lista se rellena mientras se pulsa, y esa lista solo
  traga ese error, tras haberse tratado el clic. Tests en `BackgroundJobsCtrlTests` y `KntListViewTests`.
  **T.3b**: la pestaña *Scheduled* del panel (`BackgroundJobsCtrl.LoadScheduledAsync`, fuera del hilo de la UI, la última respuesta gana; se lee al
  elegir la pestaña, otra vez cuando un trabajo programado empieza o termina y, 3a.2, cada `JobPanelRules.ScheduledRefresh` mientras se ve, sin
  mensajes si falla, porque un testigo que caduca no es un cambio de un trabajo): una línea por trabajo periódico de cada repositorio vinculado
  (`JobScheduledRules.Rows`, con `Jobs.GetSettingsAsync`/`GetStatesAsync` de su servicio; uno que falla se dice en `ScheduledError`), las de otra
  instalación solo para ver (T35) y, como «This computer» (T32), el autoguardado y la revisión de alarmas, con lo que anota la app
  (`DesktopJobs.LastAutoSave`, que pone `SaveNotes` solo en el autoguardado, y `LastAlarmsCheck`, `MessagesManagementCtrl`). «Run now»
  (ProjectManager+ en su repositorio, `Store.Security.IsAuthorized`; si no, `NotifyAccessDenied`) y «Settings ...»: `JobSettingsCtrl`
  (`[KntAuthorize(Admin)]`, el repositorio de la línea o el activo; modal, `Views/JobSettingsForm` en código, un grupo por trabajo con las reglas de
  `JobSettingsEdit`: la ventana, vacía y desactivada con «Every day at», y sin el límite de cada ejecución, T38-T39; guardar junta con `JobScheduledRules.Merge` y llama a `KntJobEngine.RefreshAsync`). La opción «Background work on this
  computer» (*Options*, `GeneralConfig.BackgroundWork`, `OptionsModel.BackgroundWork`; **apagada por defecto**, T36) es
  `DesktopJobHost.AutomaticWork`: encendida, la app hace también el trabajo automático de la mesa `Ai` (sus periódicos y empujones); la purga del
  historial y las alarmas, mesa ligera, corren siempre. Tests en `JobSettingsCtrlTests` y `OptionsModelTests`.
  **T.3c, la pestaña *Log*** (T49): las filas `Job` del historial de un repositorio vinculado (el combo, el activo primero, `LogRepositories`) en
  los últimos 7 días, con la consulta de «Repository changes» (`EntityName = HistoryEntities.Job`), 100 cada vez con «Show more»
  (`BackgroundJobsCtrl.LoadLogAsync`/`LoadMoreLogAsync`, fuera del hilo de la UI, la última respuesta gana; el error, en `LogError`): cuándo,
  el trabajo («(failed)» si falló), quién lo pidió («KNote» sin usuario) y la línea (`JobTexts.Log*`). Se lee al elegir la pestaña la primera vez,
  con «Refresh» y cuando un trabajo de su repositorio deja de correr (el motor anota la ejecución antes de cambiar su estado). «Open note» /
  «Open note ...» con `Controllers/JobNotesOpener` (ver abajo). Tests en `BackgroundJobsCtrlTests`.
- **Indexado** (`Core/SemanticIndexJob`, `Store.SemanticIndex`): un trabajo a la vez en la app, del `Store` y no del
  editor (el editor se puede cerrar), como un trabajo de la mesa `Ai` del motor de la app (T.2a; antes, su propio `Task.Run`) con el
  `ServiceRef` del repositorio (el usuario y el rol de la app; la autorización de comandos está activa). `ResourceProcessingJob` y
  `DocumentProcessingJob`, igual: sus ventanas no cambian. **`DocumentProcessingJob` tiene varias ejecuciones** (T.3a, T24): una
  `DocumentProcessRun` por resumen, traducción o resumen de un periodo (su servicio, repositorio, petición, `JobId` del motor y progreso, con su
  puesto mientras espera), la más nueva primero; la misma petición (`DocumentProcessRules.RunKey` con el modelo) da la que hay, 5 vivas como
  mucho por repositorio, y se olvidan las terminadas pasadas las 20. Cada una es un trabajo propio del motor (`DesktopJobs.RunOwn`, dueño = su
  clave); `Find`/`FindPeriod` dan la que sigue cada ventana (la viva o la última), `DocumentProcessRun.Cancel` la quita de la cola o la para, y
  `CancelAll` las cancela al cerrar la app. `DocumentProcessingProgressChanged` lleva la ejecución (`Run`): cada ventana solo atiende la suya, y
  un cambio en la mesa `Ai` vuelve a publicar las que esperan (su puesto). `StatusBarText`: la que corre y «(+N queued)». El del índice publica su progreso en `Store.Events`
  (`SemanticIndexProgressChanged`, en el hilo de la UI, unas pocas veces por segundo) para la pestaña y la barra de
  estado de la ventana principal. Al cerrar la app se cancela (lo hecho se conserva). Mientras dura, la puesta al día que pide la búsqueda de ese
  repositorio (`IndexRefreshJob`, en la misma mesa `Ai`) espera su turno.
- **Búsqueda** (`NotesSearchParamCtrl`): «Search by: Words / Meaning», solo si el repositorio elegido puede
  (`Store.CanSearchByMeaningAsync`: índice con filas y su modelo en esta instalación); con «Meaning» se desactivan las
  opciones de la búsqueda por palabras. `NotesSelectorCtrl` carga la lista con `SemanticSearch.SearchAsync`
  (`ByMeaning`, `PendingNotes`, `UpdateIndexAsync`); `NotesSelectorForm` muestra «Similarity» y «Fragment» (columnas no
  enlazadas, con `CellFormatting`; **`AutoGenerateColumns = false` después de configurarlas**: si no, el grid las
  regeneraba y movía los índices), ordenada por parecido, con el aviso de las notas sin poner al día y «Update index».
  **Filtro** (`NotesFilterParamCtrl`): «Talks about…», solo si el repositorio puede (oculto, los atributos ocupan su
  sitio). Imprimir y exportar no llevan el fragmento. Las palabras en los recursos (4.6a, D18): «Search in resources» en la
  búsqueda, junto a «Search in note tasks», y bajo «Description» del filtro, «Also in the note tasks» y «Also in the resources»;
  las mismas opciones que la Web. Buscar fotos y documentos (4.6b, D14): «Find: All / Photos / Documents» en la búsqueda por significado
  (`NotesSearchDto.ResourceKind`); `NotesSelectorCtrl` carga `ResourceSearchHitDto` como filas de la lista (`ByResources`, `ResourceHits`,
  miniaturas con `GetThumbnailAsync`, cómo se abre con `ResourceToOpen`) y `NotesSelectorForm` muestra la miniatura, el recurso y la página;
  doble clic abre el recurso (una foto o un PDF en `DocumentPageForm`, en su página; otro documento con su programa) y el menú contextual
  tiene «Open resource» y «Open note». Con fotos, «Gallery» abre `Views/ResourceGalleryForm` (no modal, miniaturas grandes, sincronizada con
  la lista; posición en `AppUserState.ResourceGalleryWindow`). Imprimir y exportar se niegan con una lista de recursos.
- **«Update index»** del aviso (4.6b): para un Admin, `NotesSelectorCtrl.RunFullIndex` lanza `Store.SemanticIndex` (como «Update now»),
  con su progreso en la barra de estado y el botón desactivado mientras corre otra indexación; al terminar, la búsqueda se
  repite si la lista sigue siendo la misma (`_searchAfterIndex`, que anula cualquier carga nueva). El aviso (`SemanticIndexTexts.PendingInSearch`
  con `NotesForFullRun`/`NotesWithoutFiles`) solo sale si hay pendientes que una indexación completa puede poner al día.
  **La búsqueda no espera al índice** (T.2b, J6, T5): busca con los vectores que hay y la puesta al día va en segundo plano
  (`NotesSelectorCtrl.IndexBeingUpdated`, el aviso lo dice); cuando el `IndexRefreshJob` de su repositorio termina con notas puestas al día
  (`ApplyJobChanged`, desde `JobChanged`), el aviso dice `SemanticIndexTexts.IndexUpdated` con «Search again» (`UpdateIndexAsync`), sin cambiar la
  lista sola. Las notas parecidas de una nota pendiente se calculan con sus vectores anteriores y lo dicen (`NoteBeingUpdated`).
  **Con el mantenimiento del índice activo** (KNote Atlas 3a.1, ver el `CLAUDE.md` raíz) no se pide nada: el aviso dice quién las pondrá al día
  (`NotesSelectorCtrl.IndexMaintainedBy`, sin «Search again»; «Update index» sigue para un Admin), y las parecidas, `NoteMaintained`. La app registra
  `IndexMaintenanceJob` (apagado de serie): solo corre con «Background work on this computer» y Staff en su repositorio (`DesktopJobHost.CannotRun`);
  `DesktopIndexRefresher.Nudge` lo empuja con cada nota guardada, y `SemanticIndexJob.Start(..., cause)` (la puesta al día tras un resumen o los
  recursos) es un empujón si esta app tiene su testigo, y nada si lo tiene otra instalación. Tests en `IndexMaintenanceDesktopTests`.
  **3a.2**: también registra `ResourcesMaintenanceJob` (las fotos y los documentos, apagado de serie, de noche), con los proveedores de chat de
  `Settings.Ai.Providers` (el LLM recomendado del repositorio, sin reserva) y Staff (`DesktopJobHost.CannotRun`); cuando hizo algo, la puesta al día
  del índice de siempre en el hilo de la UI (`SemanticIndexJob.Start` con `AtlasJobProgress.AfterResources`).
- **Búsqueda y filtro largos** (4.6b, pedido por el propietario): la pestaña *Search/Filter* (`KNoteManagementCtrl.RefreshActiveFilterWithServiceRef`)
  no usa el cursor de espera, sino `Views/WorkProgressForm` (`IViewKNoteManagement.ShowWorkInProgress`): una ventana sobre
  la principal, que se muestra si dura más de 400 ms, con barra en movimiento y «Cancel». `NotesSelectorCtrl.LoadSearchEntities`/
  `LoadFilteredEntities` reciben un `CancellationToken`: cancelado, la lista se queda como estaba (`LastLoadCanceled`); lo que hace el
  repositorio no se para, solo no se usa. Volver a la pestaña (`GoActiveFilter`) repite la última búsqueda o filtro con
  `bringIndexUpToDate: false` (sin la puesta al día del índice; «Update index» y una búsqueda nueva sí la hacen): con Ollama sin GPU,
  cada vuelta esperaba a esa puesta al día. Los menús **Folders explorer**/**Search panel** (F11, Mayús+F11) solo cambian
  `tabExplorers.SelectedIndex`: su `SelectedIndexChanged` carga la lista (si `SelectTab` lo llamaban también los menús, la cargaba dos
  veces, dos búsquedas a la vez). El árbol de carpetas sigue con el cursor de espera. `Core/WaitCursor` cuenta los vivos: el
  árbol (`FoldersSelectorForm.RefreshView`, `async void`) acababa después del de `OnInitialized` y, al restaurar «el valor anterior»,
  dejaba el cursor de espera para siempre.
- **Historia de la nota** (H.3): la última pestaña de `NoteEditorForm`, «History», creada en código (`CreateHistoryTab`, con el icono
  `KntIcon.History`, el suyo: no el de «Undo»): los cambios, el más nuevo primero, 100 cada vez con «Show more» (`NoteEditorCtrl.GetHistoryAsync`), leída al mostrar la
  pestaña y tras guardar con ella abierta (gana la última petición). «See this version» (doble clic, Enter) abre `NoteVersionCtrl`
  (incluido, sin `[KntAuthorize]`) con `NoteVersionForm`, también creada en código: la versión de solo lectura, con el aviso si incluye
  cambios posteriores y la descripción en un `KntEditView` con las reglas de la nota (saneada, sin scripts salvo los de sus diagramas),
  que arranca en `OnShown`. Tests en `NoteVersionCtrlTests`. «Compare» (H22) abre `NoteCompareCtrl` (incluido) con `NoteCompareForm`, en
  código: la casilla «Compare with the current note» y la comparación del `Service` como HTML (`NoteCompareCtrl.Html`: **todo texto escapado**,
  sin scripts) en un `KntEditView`. «Restore» (H23; también en `NoteVersionForm`, si el editor se lo da) solo en la ventana propia del editor
  (`NoteEditorCtrl.CanRestoreVersions`: `EditMode` y no consulta) y en las filas de `NoteHistoryPageDto.Restorable`:
  `NoteEditorCtrl.RestoreVersionAsync` pregunta, guarda antes los cambios con `SaveModel` (si no puede, no restaura), restaura, vuelve a
  cargar la nota (`LoadModelById` + `OnSavedEntity`, que avisa a las listas) y muestra los avisos. Tests en `NoteCompareCtrlTests`.
  `ModelToControls` olvida la carpeta elegida a mano en el editor (`_changedFolder`): era de la nota mostrada antes y, tras restaurar
  una versión de otra carpeta, guardar volvía a dejar la nota en la elegida.
- **«Undo» del editor de notas** («Discard the unsaved changes»): `NoteEditorCtrl.DiscardChangesAsync` pregunta y **vuelve a leer la nota**
  (`LoadModelById`; una nota nueva vuelve a quedar en blanco en su carpeta, `NewModelCoreAsync` sin redibujar y un solo `RefreshView`). Antes
  solo repintaba la nota en memoria, donde ya están las tareas, recursos (editados sobre el mismo objeto), alarmas, relaciones, atributos y el
  tipo hasta guardar la nota: no deshacía casi nada. El botón se activa con cualquier cambio sin guardar (`NoteEditorForm.MarkUnsaved`, en
  cada alta, edición o borrado de esas partes, la carpeta, el tipo y al escribir) y se desactiva al dibujar la nota (`ModelToControls`) y
  tras un guardado correcto, también el autoguardado (`RefreshViewOnlyRequiredCtrl`). `LoadModelById` dice el error del servicio si la
  nota ya no se puede leer. Tests en `NoteEditorCtrlDiscardChangesTests`.
- **Notas borradas** (H24, H27): *Edit* › «Recover deleted notes ...» (debajo de «Delete note», creado en código en `KNoteManagementForm`;
  el nombre no se lee como «Delete note») abre `DeletedNotesCtrl` (`[KntAuthorize(Staff)]` en el repositorio seleccionado, modal) con
  `DeletedNotesForm`, en código: la lista, «See this version» (`NoteVersionCtrl` con la fila `Deleted`), «Recover» (dice lo que no volvió y
  ofrece abrir la nota) y, para un Admin del repositorio, «Remove permanently». Al cerrar, si recuperó alguna, la ventana principal vuelve a
  leer su lista. Tests en `DeletedNotesCtrlTests`.
- **Cambios del repositorio** (H28): *Edit* › «Repository changes ...», debajo de la anterior, abre `RepositoryChangesCtrl` (`[KntAuthorize(Guest)]`
  en el repositorio seleccionado, modal) con `RepositoryChangesForm`, en código: los filtros arriba (cada cambio vuelve a leer la lista; gana
  la última petición), la lista con «Show more» y, al pie (`FooterButtons`), «Open note» (también doble clic), «See this version» (cualquier
  línea de una nota salvo donde se sabe que no queda copia, `HistoryRules.CanSeeVersion`) y «Recover deleted notes ...», que abre `DeletedNotesCtrl` con `SelectedNoteId` (`RepositoryChangesCtrl.DeletedNoteOf`:
  la nota de la línea de borrado elegida; `DeletedNotesForm` la selecciona al abrir si está). Sin «Recover» propio. «Recover deleted notes ...» solo para Staff+
  (`RepositoryChangesCtrl.CanRecover`). **El estado de cada línea** (H31, también en la pestaña «History» del editor): la columna «State»
  (`StateText`), el color de la fila (`Utils/HistoryRowColors`, con su versión oscura) y la leyenda debajo (`Views/HistoryStatesLegend`, solo
  los estados que aparecen); los estados los da el `Service`. La estructura solo sale para ProjectManager o superior: la deja fuera el
  `Service`. **Las ejecuciones de los trabajos** (T48, «Background jobs», para cualquier usuario), sin estado ni
  versión: «Open note» abre la nota que tocó y, con varias, el botón dice «Open note ...» (`OpenText`) y `Controllers/JobNotesOpener` pregunta
  cuál con `Views/JobNotesForm` (`IViewJobNotesChooser.ChooseJobNote`, que implementan las vistas de «Repository changes» y «Background jobs»):
  las que siguen existiendo, `JobLogRules.NotesToOpen`. Sus botones se crean con el texto más largo, porque `FitTexts` mide el inicial. Tests en `RepositoryChangesCtrlTests`.
- **Botones al pie de las ventanas hechas en código** (`Views/FooterButtons`): 75 × 29 como los del Designer, escalados con el formulario,
  y más anchos (`FitTexts` en `OnLoad`) solo si su texto no cabe. **No `AutoSize`**: se medía a la escala de Windows y el formulario lo volvía a
  escalar (al 200 %, 96 de alto en lugar de 62).
- **Retención del historial** (H25): la pestaña «History» de *Edit repository properties* (`RepositoryEditorForm.CreateHistoryTab`, en
  código; solo en modo `Management`, que pide Admin). `RepositoryEditorCtrl` la lee con las demás pestañas de administración y la guarda con
  «Accept», tras sus validaciones y, si se acorta algo, el aviso de `HistoryRules.RetentionReductions` (Sí/No). También «Days of the
  background jobs log» (`JobLogDays`, T50: 0 no anota los trabajos).
- **Notas parecidas**: tercera lista «Similar notes» en la pestaña «Trace notes» de `NoteEditorForm`, debajo de las
  relaciones (creada en código, envuelve el `SplitContainer` del Designer), plegada si no hay índice utilizable o la nota
  es nueva; se calcula al abrir la pestaña y al cambiar de nota o de relaciones con ella abierta.
  `NoteEditorCtrl.GetSimilarNotesAsync` quita también las relaciones añadidas y aún sin guardar; doble clic abre la nota;
  «Relate» (no en el editor incrustado ni en modo consulta) abre el editor de relaciones con la nota elegida. Sin botón
  aparte en la vista previa: es el editor incrustado, que ya tiene la pestaña.
- **Sin evaluación de la búsqueda**: el laboratorio («Search evaluation») es solo de la Web.
- **El texto de un documento** (etapa 4, 4.4b): `Views/DocumentTextForm` (sin `Ctrl` propio: usa `NoteEditorCtrl`
  `GetDocumentTextAsync`/`ReadDocumentAsync`), desde «Describe ▾» de los recursos del editor de la nota, «Text of the selected
  document», solo para un documento guardado (`NoteEditorCtrl.CanReadNow`). Muestra el texto **entero** (`DocumentTexts.Readable`),
  metido en la caja a trozos con una barra de progreso, y «Read document» / «Read again» (pregunta). Los ficheros de los
  recursos, hasta 200 MB (`ResourceFileRules.SizeError` al elegirlos, como la Web).
- **El resumen de los documentos** (4.4c): «Describe ▾» del editor de la nota describe las fotos y resume los documentos
  (`NoteEditorCtrl.DescribePhotosAsync`, con `AiDocumentSummarizer` para los documentos) y «Short summary of the selected document»;
  la sección *Process pending resources* (`RepositoryResourcesCtrl`) tiene las casillas «Photos» y «Documents» (`Options`) y
  (4.5a) «Scanned pages» y «Also the pages with… (OCR layer)» (`ScannedPages`, `OcrPages`).
- **Transcribir un documento** (4.5b): «Transcribe scanned pages» en `DocumentTextForm` (y «Describe ▾», «Transcribe the scanned
  pages of the selected document…», que abre esa ventana y empieza): `NoteEditorCtrl.TranscribePagesAsync` (página a página con
  `AiPageTranscriber`; el botón cancela al momento, y cerrar la ventana también) y el resumen al final de un documento que lo
  esperaba. El modelo sale de `NoteEditorCtrl.ChatClientFactory` (`internal`, para los tests). «See the original page» con el selector
  de página (el cursor lo pone, `DocumentTexts.PageAt`) abre `Views/DocumentPageForm`: el PDF en esa página (WebView2, `#page=N`).
- **Resumir un documento largo** (etapa 2, 2.1a2): «Describe ▾ → Extended summary of the document...» y el botón «Extended summary...»
  de `DocumentTextForm` llaman a `NoteEditorCtrl.ShowLongDocumentSummaryAsync`, que abre `LongDocumentSummaryCtrl`
  (`[KntAuthorize(Staff)]`, `IViewLongDocumentSummary`, `Views/LongDocumentSummaryForm`, no modal): idioma (lista de
  `SummaryTexts.Languages` y texto libre; el último del repositorio en `AppUserState.Session.SummaryLanguages`), extensión y modelo
  (por defecto el de `Store.GetPhotoDescriberAsync`: el LLM recomendado del repositorio o el último elegido); «Estimate»
  (`AiDocumentProcessor.EstimateAsync`), «Generate» (`Store.DocumentProcessing.Start`; desde la T.3a, varios en la cola de la mesa `Ai`, uno tras otro, 5 como mucho:
  `SummaryTexts.TooMany`; la estimación dice cuántos trabajos hay delante, `DesktopJobs.AiJobsAhead`), el progreso de la ejecución de su documento y tipo (`Run`, `Store.DocumentProcessing.Find`) por `DocumentProcessingProgressChanged` y en la barra de estado de la ventana principal,
  «Cancel» y «Open the note» (`NoteEditorCtrl`). Cerrar la ventana no para el trabajo; abrirla otra vez para ese documento lo muestra.
  «Transcribe them first» lanza `TranscribeRequested`, que abre `DocumentTextForm` transcribiendo. `SaveSettings` es `internal` para
  los tests (`Store.SaveConfig` escribe la configuración real). Tests en `LongDocumentSummaryCtrlTests` y `DocumentProcessingJobTests`.
  **Traducir** (2.1b2): «Describe ▾ → Translate the whole document...» y el botón «Translate document...» de `DocumentTextForm` abren
  el mismo `Ctrl` con `LoadAsync(..., EnumDocumentProcessKind.Translate)`: sin extensión (la vista oculta «Length» y en su sitio pone la
  traducción sin terminar con «Continue»), idioma obligatorio y propio (`AppUserState.Session.TranslationLanguages`). `ContinueAsync`
  sigue la última sin terminar (`GetDocumentTranslationsAsync`); `GenerateAsync` al idioma de esa pregunta antes (Sí: continuar; No:
  otra; Cancelar: nada). `Progress` es el del documento y del mismo tipo; tras una traducción que para, recarga las traducciones.
  «Open the note» también tras cancelar o fallar una traducción (`SummaryTexts.HasNote`). La ventana escucha también los trabajos del
  índice y de los recursos (`OnOtherJobChanged`): al terminar, el trabajo pone al día el índice con la nota nueva y, sin eso, «Generate»
  y «Continue» seguían desactivados hasta tocar otro control.
  **Desde el asistente** (2.1b2b, `process_document`): `Core/KNoteAiToolsHost` (con el repositorio del asistente) da el modelo de la
  ventana (`Store.GetPhotoDescriberAsync`) y, aceptada la tarjeta, lanza `Store.DocumentProcessing` en el hilo de la UI (como un clic:
  el trabajo publica ahí su progreso); detrás de otros trabajos queda en cola y la tarjeta dice cuántos hay delante (`AiJobsAhead`); con 5, `SummaryTexts.TooMany`. Tests en
  `KNoteAiToolsHostDocumentTests`.
  **Copiar a la descripción** (2.1b2): `DocumentTextForm` recibe de `NoteEditorForm` (solo en modo edición) `InsertTextInDescription`,
  y su botón «Copy to description» (activo con texto seleccionado) le pasa la selección: limpia (`DocumentTexts.ForDescription`, sin
  los títulos de las páginas ni sus marcas), se inserta en el cursor en un párrafo propio (`DocumentTexts.InsertBlock`; en HTML, como
  párrafos) y desde la vista de navegación abre antes el editor Markdown. No si la descripción está bloqueada.
- Tests: `RepositoryAiModelsCtrlTests`, `RepositorySemanticIndexCtrlTests`, `NotesSelectorCtrlMeaningTests`,
  `NoteEditorCtrlSimilarNotesTests`, `AiEmbeddingGeneratorsTests` y sus filas de `ControllerAuthorizationMatrixTests`.

## Tests (`ClientWin.Tests`)

Proyecto MSTest hermano (parte de `KNote.slnx`, referencia `ClientWin.csproj` directamente), con su propio
`ClientWin.Tests/CLAUDE.md` — léelo antes de tocar o añadir tests aquí, especialmente la convención de
"fakes hechos a mano" (`Fakes/`, sin Moq/NSubstitute) y la suite `RequiresRealAiProvider` (smoke tests
reales contra OpenAI/Anthropic/Ollama, pensada para detectar roturas tras actualizar los paquetes NuGet de
IA — no se ejecuta por defecto).

### Asistente de IA: qué es de `KNote.Ai` y qué de `ClientWin`

La construcción del `IChatClient` por proveedor (`AiChatClientFactory`) y las tools (`KNoteAiTools`:
`search_notes`, `get_note_details`, `create_task`) viven en el proyecto compartido **`KNote.Ai`** (carpeta
`Ai/`), que usa también `Server`; ahí están además todos los paquetes NuGet de IA (`ClientWin` los recibe por
la referencia al proyecto). `KNoteAIAssistantCtrl.ApplyProvider` los combina:
`AiChatClientFactory.Create(providerRef, new KNoteAiTools(ServiceRef.Service, new KNoteAiToolsHost(Store, ServiceRef)).GetTools())`.
Cada turno envía las tools de ese momento (`KNoteAiTools.GetToolsAsync`, que dependen del índice y del glosario).
Lo que hace el modelo («Thinking…», «Using search_notes») se ve como en la Web, hasta que vuelve a escribir
(`ActivityChanged`): en la barra de estado y en la vista de chat, bajo la respuesta que llega (`AiChatWebRenderer.ShowActivity`).
El razonamiento va plegado encima de la respuesta (`AiChatHtml`); `replaceLast` lo deja abierto entre repintados.
Las acciones: la tarjeta es HTML de `AiChatHtml` y responde con `postMessage('knt-actions:...')`, que `AiChatWebRenderer`
convierte en `ActionsAnswered`; `KNoteAIAssistantCtrl.AnswerActionsAsync` ejecuta lo aceptado. En la vista Markdown, sin
tarjeta, se pregunta con un cuadro de diálogo (todo o nada) que dice lo mismo que la tarjeta (`AiActionRules.PlainCardText`: la estimación de `process_document`, el texto nuevo de `replace_note_text`). `KNoteAiToolsHost.CanChangeNote` no deja cambiar una nota abierta
en un editor (`Store.IsNoteBeingEdited`: al guardar pisaría el cambio) y `OnNoteChanged` publica `EntitySaved<NoteExtendedDto>`.

- **Archivos del mensaje** (`KNoteAIAssistantCtrl.PendingAttachments`, solo con `PersistSession`): el botón **Attach**, Ctrl+V
  (`Utils/KntClipboardFiles`, común con el chat room) o soltarlos en la caja; `KNoteAIAssistantForm` los muestra en `_attachmentsBar`.
  `SaveAttachmentsAsync` los guarda antes de enviar y deja `TurnAttachments`, que `RunTurnAsync` pasa a `AiTurnAttachments`; si el
  modelo falla, se quedan. Las imágenes de la conversación van como `data:` (`PreviewOf`, cargadas al abrir una sesión): la URL de un
  recurso puede ser de otra instalación.
- **Foco y scroll del chat**: al desactivar la caja del mensaje, WinForms pasa el foco al siguiente control, el WebView2. Al terminar el
  turno entraba en la página, en su primer elemento enfocable (el `<summary>` del razonamiento de la primera respuesta), y el navegador
  subía a mostrarlo. `StatusProcessing` deja `ActiveControl = null` antes de desactivarla. Una imagen del mensaje toma su altura al
  cargarse, después de bajar al final: la página vuelve a bajar en su `load` (si no, deja de seguir la respuesta y el indicador de
  espera queda fuera de la vista). Con imágenes lisas no se ve: se decodifican al instante; hay que probarlo con una tipo foto.
- `KNoteAiTools` recibe `IKntService` (no `ServiceRef`), así que sus tests corren contra los fakes de
  servicio (`Fakes/FakeKntService.cs`) sin base de datos real. Lo que `create_task` hace distinto en cada
  aplicación lo pide a un `IKNoteAiToolsHost`; el de `ClientWin` es **`Core/KNoteAiToolsHost`**:
  - destino de la nota: el repositorio del asistente (el mismo de `search_notes`/`get_note_details`): la carpeta
    por defecto (`Store.DefaultFolderWithServiceRef`) si es de ese repositorio y, si no, su Home; sin repositorio
    (`new KNoteAiToolsHost(store)`), la carpeta por defecto;
  - una vez guardada (siempre **solo por la capa Service**, `NewExtendedAsync` + `SaveExtendedAsync`), la abre
    con el mismo camino "editar nota existente" que el resto de la app: `NoteEditorCtrl.LoadModelById(service,
    noteId, false)` + `.Run()`, sin tocar su `View` ni precargar `Model`. Queda en manos del usuario modificarla,
    dejarla o borrarla. **Con `false`**: `Run()` ya refresca la vista, y dos refrescos a la vez (`ModelToControls` es
    `async void`) mostraban cada relación de la nota dos veces (le pasaba a «Open the note» del resumen extendido).
  - Como la tool se ejecuta dentro de la pipeline async del SDK de IA, que puede perder el
    `SynchronizationContext` de UI, `KNoteAiToolsHost` lo captura en su constructor (siempre en el hilo de UI:
    se construye en `ApplyProvider`, al que solo se llega desde manejadores de UI) y usa
    `_uiContext.Post(...)` antes de construir el `NoteEditorCtrl`/`Form`; sin ello WinForms lanzaría una
    excepción de acceso entre hilos. Es la única dependencia de `Core` hacia `KNote.ClientWin.Controllers`
    (la dirección opuesta a la habitual), justificada por necesitar lanzar un `Ctrl` completo.
- **Cada turno** (`GetCompletionAsync` y `StreamCompletionAsync`) es el común de `KNote.Ai`
  (`AiChatTurnStreamer`, el mismo del asistente Web): se envían el prompt de sistema y los turnos anteriores
  (`ChatTurns`), y el turno solo se añade a la conversación (`ChatTurns`, `ChatMessages` para los scripts,
  totales) cuando la respuesta termina, así que un fallo del proveedor no deja mensajes huérfanos. El uso de
  tokens es el que da el proveedor (en streaming también); si no lo da, se estima. **Parar una respuesta**
  (`StopAnswer`, el botón Send pasa a Stop mientras se responde, como en la Web): cancela el turno, que termina con una
  `OperationCanceledException` (también si el SDK del proveedor la envuelve en otra) y no añade nada; la vista lo marca
  como parado (`AiChatHtml.StoppedAnswer`) y la pregunta y sus archivos siguen en la caja. Ctrl+Enter nunca para.
- **Repositorio del asistente** (`KNoteAIAssistantCtrl.ServiceRef`): donde buscan las tools, donde `create_task` guarda
  (`KNoteAiToolsHost(store, repositorio)`: la carpeta por defecto si es de ese repositorio; si no, su Home) y donde
  están las sesiones. Se elige en el combo "Sessions in the repository" del panel de sesiones
  (`KNoteAIAssistantForm.comboRepositories`, entre `Repositories`: los enlazados donde el rol permite las sesiones,
  Staff) y cambiarlo empieza una conversación nueva, como cambiar de proveedor (`SetRepository`, tras
  `LeaveSessionAsync`). El abierto desde el menú (`PersistSession`) empieza en el último elegido
  (`AppUserState.Session.LastAiRepositoryId`; si ya no está enlazado, el de la carpeta activa); un script, en el de la
  carpeta activa. El título y la barra de estado dicen el repositorio. `ApplyRepository` es `internal` para los tests
  (`SetRepository` guarda la configuración real).
- **Sesiones** (persistencia de las conversaciones, `IKntService.AiSessions` del `ServiceRef` del asistente,
  el mismo en el que trabajan las tools; formato común con la Web, ver `CLAUDE.md` raíz). Solo si
  `PersistSession`: lo activa `KNoteManagementCtrl` al abrir el asistente desde el menú
  (`ShowAIAssistantView(autoCloseCtrlOnViewExit, persistSession)`); los scripts que manejan el `Ctrl`
  (`ShowAIAssistantView()`, el motor "ln" de `Store.RunNaturalLanguageCode`) no crean sesiones salvo que pongan
  `PersistSession = true`. Se guarda tras cada respuesta (modo Stream y Completion); si falla, queda
  `SessionPendingSave` y se reintenta antes de dejar la conversación (`LeaveSessionAsync`: nueva conversación,
  cambio de proveedor, prompt del catálogo, otra sesión) o al cerrar; si vuelve a fallar, el usuario decide si
  la descarta. `OpenSessionAsync` retoma una sesión con su proveedor y modelo
  (`AiProviderSelection.ForSession`) o, si ya no están configurados, con el preferido (`GetPreferredProvider`),
  avisando. `KNoteAIAssistantForm` muestra las sesiones en un panel a la derecha (`splitSessions`, plegado si
  no hay persistencia): elegir una la retoma. Su vista Markdown muestra la conversación tal como se guarda en la
  nota (`AiChatSessionTranscript.Write`, con los comentarios `<!-- knt-ai:... -->` y el uso de cada respuesta en
  ellos), haya o no persistencia. Sustituye al antiguo "guardar al salir" como nota con la etiqueta
  `[AIAssistant]`.
- `KNoteAIAssistantCtrl.SetChatClientForTesting` es `internal` (no `private`) solo para que los tests usen
  un `IChatClient` fake (`[assembly: InternalsVisibleTo("KNote.ClientWin.Tests")]` en
  `Properties/AssemblyInfo.cs`); `AiChatClientFactory.ResolveApiKey` lo es por lo mismo en `KNote.Ai`.
