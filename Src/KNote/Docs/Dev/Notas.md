# Notas: guardado, recursos, HTML, alarmas y tareas

Detalle para trabajar en las notas y sus partes. Reglas generales en el `CLAUDE.md` raíz y en `Service/CLAUDE.md`.

## Fecha de modificación

- Solo la cambian **los datos propios de la nota**: tema, texto, etiquetas, tipo, carpeta y atributos (también moverla y
  cambiar sus etiquetas, `PatchFolderAsync`/`PatchChangeTagsAsync`). Sus recursos, tareas, alarmas, relaciones, su ventana de
  post-it y lo que escribe la IA en los recursos, no. Igual en la Web, `ClientWin` y el asistente.
- Lo decide un solo punto, `KntNotesSaveAsyncCommand`, **comparando con lo guardado** (`Model/Core/NoteChangeRules`: sin valor =
  vacío, CR LF = LF, sin los espacios del final; el estado, `InternalTags`, no cuenta), no con las marcas `IsDirty` del editor,
  que se activan con valores que nadie cambió. Si conserva la fecha, `UpdateAsync(..., keepModificationDate: true)`. El log de
  Trace dice qué campo la cambió. `IsDirty()` sigue decidiendo **si** se guarda.
- Crear una nota conserva las fechas que trae (las dos ORM).
- Los editores cargan la nota con `SetEmptyTextsForEditing` antes de `SetIsDirty(false)`; el editor de `ClientWin` no devuelve
  el estado al modelo.
- Tests: `Tests/NoteChangeRulesTests`, `RepositoryParityTests/NoteDatesParityTests`, `ServiceTests/NoteModificationDateServiceTests`,
  `ClientWin.Tests/NoteEditorsModificationDateTests`.

## Recursos

- **Nombre único en su nota** (índice `NoteId + Name`). `KntNotesSaveResourceAsyncCommand`, por donde pasan todos los guardados de
  recursos, lo comprueba **antes de escribir el fichero** (`IKntNoteRepository.GetResourceIdByNameAsync`) y devuelve un `Result`
  no válido con `ResourceFileRules.DuplicateNameError` (sin eso, se sobrescribía el fichero del otro recurso). El índice queda como
  última defensa.
- **Contenido**: `GetResourcesAsync`/`GetExtendedAsync` dan los recursos sin el contenido de sus ficheros
  (`UtilManageResourceContent(r, readContent: false)`); los guardados en la BD (`ContentInDB`) lo traen con su fila. Quien lo
  necesita lo lee: `GetResourceAsync` (también la IA), el editor de recursos y «Save as», los informes (la ruta del fichero) y la
  fusión del *message broker* (`KntNotesSaveExtendedAsyncCommand`). Guardar un recurso sin contenido conserva su fichero. **Un uso
  nuevo del contenido tiene que leerlo él.**
- **URL raíz de los recursos** (`RepositoryRef.ResourcesContainerRootUrl`): en `ClientWin`, vacía es la de su carpeta
  (`Model/Core/ResourcesRootUrl`, al aceptar el editor de repositorios y al arrancar). **No es `Uri.AbsoluteUri`**: solo se escapan
  los símbolos ASCII (espacio, `#`, `%`, `&`…), porque el motor del editor HTML (IE) no encuentra la imagen si los acentos van como
  `%C3%A9`. En el `Server`, vacía tiene su propio significado (ver `Server/CLAUDE.md`).
- Tamaño máximo: `KntConst.MaxLenNoteResourceFile` (200 MB, `ResourceFileRules`).
- Tests: `Tests/ServiceTests/NoteResourceFilesServiceTests`, `RepositoryParityTests/ResourceNameParityTests`.

## HTML de las notas, Mermaid y citas

- **Saneado**: el HTML de las descripciones (tras Markdig) pasa por `Service/Core/KntHtmlSanitizer` (paquete HtmlSanitizer) con
  las mismas reglas en las dos apps: `IKntNoteService.UtilMarkdownToHtml`/`UtilSanitizeHtml` en `ClientWin` y
  `POST api/notes/html` en la Web. Escribe los colores como `#rrggbb` (el editor HTML de `ClientWin` es IE7, sin `rgba()`).
  Tests en `Tests/KntHtmlSanitizerTests`.
- **Mermaid**: Markdig escribe un bloque ` ```mermaid ` como `<pre class="mermaid">` con la definición como texto (escapada por el
  saneador; `Tests/ServiceTests/NoteHtmlMarkdownTests`) y cada app lo dibuja con `mermaid.min.js` + `kntMermaid.js` (tema según el
  color del texto, cola de dibujos, redibujo al cambiar el tema). **Una sola copia** en `Client/wwwroot/lib/mermaid/` (Mermaid
  11.17.2, MIT); `ClientWin` la enlaza en su `.csproj` a `Resources\mermaid\`. Para subir de versión: sustituir `mermaid.min.js`
  (el de `dist/` del paquete npm, script clásico, sin `eval`) y su `LICENSE`, y probar las dos apps.
- **Citas `#123`** (`Model/Core/NoteCitationLinker`, sobre el HTML ya saneado, sin consultar si la nota existe): solo en texto
  (no en etiquetas, enlaces ni código; no `#urgente`, `C#123`, `#0` ni `&#123;`). Abrir una nota por número pasa siempre por
  `IKntNoteService.GetCitedNoteAsync` (`api/notes/cited/{n}`), que no da las notas del sistema: los números son consecutivos y
  probarlos no debe llevar a las conversaciones de IA de otros.
- **Marca de las citas** (`NOTE_CITATION_MARK`, ámbito `SYSTEM`, clave protegida): `#` por defecto, o de 1 a 4 letras y `#` (`KN#`)
  donde `#123` ya es otra cosa en las notas (tickets de Redmine). La regla está en `NoteCitationLinker` (`IsValidMark`,
  `NormalizeMark`, en mayúsculas; la cita no distingue mayúsculas); **todos sus métodos reciben la marca**. La cambia solo un Admin
  (`SaveCitationMarkAsync`, `PUT api/systemvalues/citationmark`, anotado como ajuste en el historial); se lee sin sesión
  (`GetRepositoryInfoAsync` → `RepositoryInfoDto.CitationMark`, `GET api/systemvalues/citationmark`, anónimo como el nombre: la Home
  muestra notas). El `Service` la lee de la BD cada vez (`Service/Core/KntCitationMark`: menciones, selección, resúmenes, contexto de la
  IA) y deja la copia en `RepositoryRef.CitationMark`, que leen los visores de `ClientWin` (la rellena `ServiceRef` al abrir); la Web la
  guarda en `SystemValueWebApiService` (`GetCitationMarkAsync`, olvidada al cambiar la sesión). La IA recibe la marca en `{cite}` de
  las reglas fijas (`AiPromptComposer`, con un aviso si no es `#`) y en las peticiones del resumen de un periodo
  (`PeriodSummaryPreparedDto.CitationMark`). Cambiarla hace que el trabajo de relaciones borre las `@Mentions` y las rehaga
  (`RelationsStateDto.CitationMark`; un estado sin marca es de `#`).
- **Un número dentro de un enlace de Markdown no es una cita** (`[Redmine issue: #4567](url)`, `![..](..)`, `<https://...>`): `Citations`
  y `CitedNumbers` los quitan antes de buscar, como los visores ya dejan los `<a>`.
- Ruta de una carpeta (`Home\Proyectos\KNote`): `IKntFolderService.GetPathAsync`, la única, para las dos apps.

## Alarmas que vencen

- `GetAlarmNotesIdAsync` (ids de nota, `ClientWin`, salvo las *Application info*), `ConsumeDueAlarmsAsync` (las del usuario
  actual, Staff) y `ConsumeAllUsersDueAlarmsAsync` (de todos, Admin) devuelven los mensajes vencidos de un tipo **tal como estaban
  al vencer** y los reprograman o desactivan (`KMessageDto.ApplyAlarmControl`) con una actualización condicional
  (`IKntNoteRepository.ConsumeDueMessagesAsync`: solo si siguen activados y vencidos). Así **cada alarma la recibe un solo
  consumidor** aunque consulten a la vez `ClientWin`, el `Server` y varias pestañas. Quien no pudo avisar (SMTP caído) la guarda
  como estaba al vencer.
- `GetAlarmNoticesAsync` da los datos actuales (`AlarmNoticeDto`) de los avisos *Application info* del usuario de una lista de ids.
- El correo de una alarma *Email* es común (`Service/Core/KntAlarmEmail`); un usuario sin correo es un fallo definitivo que se
  escribe en el comentario de la alarma (`KntAlarmEmail.FailedComment`).
- Los avisos *Application info* que entrega `ConsumeDueAlarmsAsync` se anotan en el registro de los trabajos como «Alarm notices»
  (`JobKinds.AlarmNotices`, solo los que consumió esa llamada), con la instalación de `IKntService.JobHost` (sin él, nada).
- Guardar una alarma no recalcula el estado de la nota («Alarms pending», `InternalTags`): lo hace el guardado de la nota.
- Tests en `Tests/ServiceTests/AlarmNoticesServiceTests`.

## Calendario de alarmas y panel de tareas

- `IKntNoteService.GetAlarmsCalendarAsync` y `GetTasksPanelAsync` (Guest, solo lectura). Reglas puras en `Model/Core`, comunes al
  `Server` y a la Web: `AlarmOccurrences.Expand` (las fechas en que salta una alarma en un rango, la periódica desde la creación de
  su nota con los mismos pasos que `ApplyAlarmControl`), `TasksWindow` (la ventana de N días, semanas o meses alrededor de una
  fecha y la fecha de corte D = min(hoy, fin)) y `TaskPanelRules` (resuelta si y solo si tiene `EndDate`; sin `StartDate` empieza
  en su creación; solape, columna, indicadores, inconsistencias).
- Los repositorios hacen la versión SQL (`GetTasksPanelCountsAsync`/`PageAsync`/`NearestAsync`), **sin `GREATEST` ni `COALESCE`
  en el solape** para usar los índices de `NoteTasks.StartDate`/`EndDate`. **Si cambia una regla, cambian las dos**:
  `TasksPanelServiceTests` compara cada tarea devuelta con `TaskPanelRules`.
- Las tareas de las notas del sistema nunca salen en el panel.
- Tests: `Tests/AlarmOccurrencesTests`, `TasksWindowTests`, `TaskPanelRulesTests`, `ServiceTests/AlarmsCalendarServiceTests` y
  `TasksPanelServiceTests`.

## Filtros de notas guardados

- `IKntSavedFilterService` (`KntSavedFilterCommands`): leer, Guest; guardar, cambiar el nombre (`Filter` a `null`: solo el nombre) y borrar, Staff.
  Siempre los del usuario actual. La API: `api/savedfilters`.
- **Cada filtro es una nota del sistema** (`KntConst.SavedFilterTag`, `@KNoteNotesFilter`, en «KNote Filters»; tipo y carpeta se crean con
  el primer guardado, leer no crea nada): el nombre es el tema, los criterios van en la descripción (JSON en un bloque de código) y una tarea
  la une a su usuario, como las sesiones de IA. Fuera del historial. No es secreto: la nota la puede abrir quien entre en su carpeta.
- Reglas puras y textos de los dos paneles en `Model/Core/SavedNotesFilterRules`: nombre único por usuario, qué es un cambio (`IsChanged`),
  leer y escribir la descripción. **Un criterio nuevo de `NotesFilterDto` se añade también a `StoredNotesFilter`, `ToStored`,
  `ToSavedFilter` y `Criteria`**, o no se guardará.
- Lo que ya no existe (carpeta, tipo, atributo) llega en `MissingCriteria`: el panel se rellena sin ello, avisa y **no aplica el filtro**
  (daría más notas de las esperadas).
- Las búsquedas y los filtros de notas no dan estas notas si no se elige su tipo o una carpeta (`KntNotesQueries` en `KntNoteCommands`, con
  `ExcludeNoteTypeIds`, sin cambios en los repositorios).
- Web: `NotesSavedFilters.razor` va fuera del `EditForm` de `NotesFilterCriteria` (que vuelve a crear a sus hijos al cambiar su modelo). Al volver
  a la página se recuerda el filtro elegido solo si sus criterios son los aplicados: con otros, guardarlo escribiría encima los de antes.
- `ClientWin`: el panel se desplaza dentro de otro (`panelScroll`), porque los controles anclados a la derecha de un panel con `AutoScroll` no
  siguen su ancho.
- Tests: `SavedNotesFilterRulesTests`, `ServiceTests/SavedFiltersServiceTests`, `InProcessIntegrationTests/SavedFiltersInProcessTests` y
  `ClientWin.Tests/NotesFilterSavedFiltersTests`.

## Filtro por atributos

- `NotesFilterDto.AttributesFilter`: cada atributo con su valor. Un atributo **Tags Value** (las dos apps guardan «A, B», separador
  `TagsValueRules.Separator`) se encuentra por el valor entero **o por uno de sus valores**: el primero, uno del medio o el último
  (`TagsValueRules.LikePatterns`, `LIKE` en Dapper y `EF.Functions.Like` en EF; un valor con `%`, `_` o `[` solo por el valor entero).
  Los demás tipos, solo por el valor entero. Antes de la 5.3a también los Tags Value se comparaban enteros: «Computers» no encontraba
  «Computers, Manufacturers» (lo necesitan las clases de las fichas). Paridad: `RepositoryParityTests/NoteAttributeFilterParityTests`.
- En las dos apps, si el atributo es una lista (Tabulated Value o Tags Value), el valor se elige de sus valores
  (`NoteKAttributeFilterSelector.razor`; en `ClientWin`, el combo editable de `NoteAttributeFilterSelectorForm`, que carga
  `NotesFilterParamCtrl.GetListValuesAsync`). Los valores marcados de un Tags Value en el editor de la Web se comparan enteros
  (`TagsValueRules.Contains`; antes, por subcadena: «Computers» marcaba también «Home computers»).
- **Los valores para elegir no son datos de la nota**: `NoteKAttributeDto.IsDirty` solo mira su propio valor, no `TabulatedValues`
  (un campo con DTO que el estado de cambios recorría como hijos). La Web los lee al mostrar los atributos y llegan del JSON como
  cambiados: la nota parecía cambiada y salir preguntaba por cambios que nadie hizo (pasó con el atributo State de las fichas). En la Web,
  `NoteKAttributes` vuelve a leer esos valores cuando la nota se lee otra vez tras guardar (no viajan en el JSON: sin esto, los valores
  marcados de un Tags Value dejaban de verse). En `ClientWin`, guardar vuelve a dibujar la lista de atributos: un atributo guardado por
  primera vez (una nota que creó KNote no tiene filas de atributos) cambia de id, y volver a editarlo no lo encontraba.

## Tipos del sistema (`@`)

Los tipos de nota y de relación cuyo nombre empieza por `@` son del sistema. Todo está en `Model/Core/SystemTypes`, que usan el `Service` y
las dos apps:

- **No es `KntConst.IsSystemNoteType`**, que habla de las *notas* (las que quedan fuera del índice, del asistente, de las citas…). Un resumen
  o una plantilla es de un tipo del sistema y se busca como cualquier nota. **No cambies una comprobación por la otra.**
- **Catálogo** (`NoteTypes`, `TraceNoteTypes`): los que conoce KNote, con la descripción que leen las personas. **Un tipo nuevo va en `KntConst` y en
  el catálogo** (`SystemTypesTests` falla si falta). La descripción se lee siempre del catálogo (`KntSystemNotes.Describe`, en los comandos
  de lectura); lo que guarda la base de datos no se reescribe.
- **Protección en los comandos** (tipos y atributos, guardar y borrar): una persona no crea, cambia ni borra uno, ni le pone `@` a uno suyo
  (`ReasonNotToSave`). KNote los crea con `KntSystemNotes.Ensure*Async`, dentro de su bypass. Un test que necesite uno lo crea con
  `AddSystemNoteTypeAsync` (`Tests/Helpers`).
- **Los que usan las personas** (`ForPeople`: `@Template`, `@Code`, `@Prompt`, `@Assistant`, `@IncludeCode`): un Admin los añade al repositorio con
  `AddSystemTypeAsync` (`POST api/notetypes/system/{name}`, `api/tracenotetypes/system/{name}`). Son los únicos que ofrecen los selectores
  (`Offered`, que conserva el que ya tiene la nota o la relación).
- **Uno con `@` que no está en el catálogo es de una persona** (creado antes de reservar la marca): sale en su lista con un aviso
  (`ListDescription`) y solo se puede renombrar sin `@` o borrar. KNote no lo cambia por su cuenta.
- **En las dos apps**, la lista de tipos y la de atributos solo tienen los de las personas; los del sistema, debajo y a petición, solo para
  leer: `ClientWin/Views/SystemItemsSection` y `Client/Shared/KntSystemItems` (+ `KntSystemTypes`).

## Relaciones de KNote (KNote Atlas 3b)

- **Tipos de KNote** (`KntConst.KNoteTraceNoteTypeNames`): `@DerivedFrom` (resúmenes y traducciones) y las sugerencias `@Mentions`,
  `@Similar` y `@Dismissed` (`SuggestionTraceNoteTypeNames`), **por su nombre exacto**, no por la `@` (`@IncludeCode`, también del sistema,
  es para las relaciones de las personas). Los crea `KntSystemNotes.EnsureTraceNoteTypeAsync` dentro de su bypass; el comando de tipos no deja crearlos, renombrarlos,
  cambiarlos ni borrarlos, y los selectores de tipo de las dos apps no los ofrecen (salvo el de la relación que se edita).
- **Las lecturas de siempre no traen las sugerencias** (`GetTraceNotesFromAsync`/`ToAsync` y todo lo que pasa por ellas: el editor, los
  informes, el asistente, KntScript): `IKntTraceNoteRepository.GetAllBy*Async(id, excludedTypeIds)` con `KntRelationTypes.SuggestionTypeIdsAsync`.
  Lo que necesite verlas las lee del repositorio o, desde la 3b.2, con su lectura propia.
- **Guardar una relación de una persona** con un tipo de sugerencia se rechaza (también desde el asistente, que no ve los tipos de KNote).
- **Borrar una nota** borra sus relaciones de KNote, en las dos direcciones, **en la transacción del borrado**
  (`IKntNoteRepository.DeleteAsync(id, history, alsoTraceNoteTypeIds)`): `DeleteExtendedAsync` solo borra una a una las que lee.
- **El historial no anota las relaciones de KNote** (`KntHistory.PrepareRelationAsync`, B14).
- Las calcula el trabajo «Suggested relations» (ver `Trabajos-en-segundo-plano.md` y `Atlas-busqueda.md`) y las escribe con
  `IKntTraceNoteRepository.ReplaceSuggestedAsync` (las salientes de un tipo de una nota, en una transacción, solo hacia notas que existen) y
  `DeleteAllOfTypeAsync`, sin historial.
- **El grupo «Suggested by KNote»** (3b.2, `IKntRelationsService.GetSuggestedAsync`, `Service/Core/KntSuggestedRelations`, Guest): una
  línea por nota (`RelationSuggestionRules.Lines`: las dos direcciones juntas; parecido, el mayor). Con el trabajo **encendido en sus
  ajustes** (`RelationsMaintenanceJob.IsOnAsync`, lo corra quien lo corra) y la nota al día, las filas guardadas
  (`IKntTraceNoteRepository.GetSuggestedAsync`, sin los pares con otra relación); **pendiente** (`RelationSuggestionRules.IsPending`: su
  último cambio, la última fila de su historial o su indexado, es posterior a la marca), `NotSavedYet` y calculado al momento: las menciones
  salientes vivas (`KntRelationsMaintainer.Mentions`), las entrantes guardadas y las parecidas vivas (5) o, sin generador aquí, las guardadas.
  Con el trabajo apagado, solo las parecidas al momento (10, `KntSemanticSearcher.SimilarNotesAsync`); sin índice ni trabajo,
  `Available = false` y las apps no muestran el grupo.
- **Confirmar** (`ConfirmAsync`, Staff, `RelationConfirmDto`): una relación de una persona sobre el par (de la que cita a la citada; una
  parecida, desde la nota vista), con tipo de las personas, orden y peso, y su línea de historial «(suggested by KNote · Mentions · Similar
  0.87)» (`HistoryPartFields.SuggestedBy`). `IKntTraceNoteRepository.AddReplacingAsync` borra las sugerencias del par en las dos
  direcciones, inserta y anota **en una transacción**.
- **Descartar** (`DismissAsync`, Staff, `RelationPairDto`): una fila `@Dismissed` desde la nota vista, que sustituye las sugerencias del par
  (`AddReplacingAsync` sin historial); idempotente. Los pares con relación de una persona, `@DerivedFrom` o `@Dismissed` no se sugieren
  (`KntRelationTypes.PairedNoteIdsAsync`); relacionarlos a mano lo deshace (el trabajo no vuelve a sugerir un par relacionado).
- `Server`: `RelationsController` (`api/relations/{noteId}/suggested`, `confirm`, `dismiss`). Web: `NoteSuggestedRelations` en la pestaña
  «Trace notes» de `NoteForm` (con «Confirm ...» → `NoteConfirmSuggestionDialog`, y «Dismiss») y `NoteSuggestedRelationsDialog` desde el
  botón «Suggested» de `NoteViewer` (sin acciones; visible si el índice puede buscar o el trabajo está encendido). ClientWin: la sección de
  `NoteEditorForm` y `NoteEditorCtrl.GetSuggestedRelationsAsync`/`ConfirmSuggestionAsync`/`DismissSuggestionAsync`; confirmar reutiliza
  `TraceNoteEditorCtrl` con `SaveAction` (guarda al momento por `ConfirmAsync`, con la otra nota fija) y añade la relación como guardada
  a la lista del editor. Plegado: `AppUserState.Session.SuggestedRelationsCollapsed` (ClientWin) y `localStorage` (Web).
- **El grafo** (3b.3, B15, `IKntRelationsService.GetGraphAsync`, `Service/Core/KntRelationGraph`, Guest): las relaciones de las personas
  y `@DerivedFrom` (las lecturas de siempre), las sugerencias de la nota **como su grupo** (`KntSuggestedRelations.GetAsync`, al momento si
  toca) y, con dos niveles, las relaciones de las vecinas con **solo sus sugerencias guardadas** (y solo con el trabajo encendido). Nunca
  una nota del sistema (su tipo o su carpeta). Elige `Model/Core/RelationGraphRules.Select` (la regla pura): como mucho 40 notas, primero
  personas, luego `@DerivedFrom`, luego sugerencias por su puesto en el grupo; 5 nuevas por vecina; «+N more» solo en las notas cuyas
  relaciones se leyeron. `RelationGraphRules.ToMermaid` escribe el texto (escapa `#`, comillas, `<>`, `&` y la comilla invertida como
  códigos de Mermaid). Sin repositorio nuevo (no hay paridad que probar).
- **Dibujo** (las dos apps): `Client/wwwroot/lib/mermaid/kntRelationGraph.js` dibuja con `kntMermaid.render` (`securityLevel: strict`) y
  engancha los nodos por su id (`…flowchart-n3-3`, Mermaid 11 no pone `data-id` en los nodos de un flowchart), sin el `click` de Mermaid.
  Zoom en el mismo script (`kntRelationGraph.zoom(raíz, 1 | -1 | 0)`): ancho del `svg` en px a partir de su `viewBox` manteniendo el centro del
  scroll; 0 lo ajusta con CSS (`width: 100%` y `max-width` de 2 veces su tamaño: sigue al ancho de la ventana; el `max-width` de Mermaid,
  su propio tamaño, dejaba vacíos los lados de una ventana maximizada); Ctrl + rueda hace
  lo mismo. Web: la ventana `Pages/Notes/NoteGraph` (`notes/graph/{id:guid}`, `KntWindows.OpenGraphAsync`, una por nota; la página llena la ventana con un contenedor flex de `height: 100%`
  dentro de `RadzenBody` y solo el dibujo tiene scroll; `kntMermaid.js` lleva a una esquina el `div.mermaidTooltip` invisible que Mermaid
  añade al `body` sin `top`/`left`: debajo de un layout de alto 100 % alargaba la ventana unos píxeles; botón «Graph
  ...» de `NoteTraceNotes` y de `NoteViewer`, sin esperas antes de abrirla; el clic en un nodo llama a `OpenNote` por
  `DotNetObjectReference` y abre el visor). ClientWin: `NoteGraphCtrl` (incluido, sin `[KntAuthorize]`) y `NoteGraphForm`, no modal, con
  `KntDiagrams.GraphPage` (la política de las notas con diagramas), el mensaje `open:n3` de WebView2 y el zoom por
  `ExecuteScriptAsync` (no lo para la CSP); cabecera sin `AutoSize` (botones de `FooterButtons`, colocados en su `Layout`, con icono delante del texto: `FitTexts` cuenta
  la imagen; el zoom, como en la Web, solo iconos con su tooltip: «Zoom out», «Fit», «Zoom in»); sin pie (se cierra con la ventana); `GraphPage` anula el
  ancho máximo de 900 del `body` y el recuadro del `pre` de la hoja de las notas: el `pre` ocupa la ventana y es lo único con scroll; el botón, en la cabecera de
  «Trace notes from» de `NoteEditorForm` (también en consulta).
- Tests: `RepositoryParityTests/TraceNotesParityTests`, `ServiceTests/RelationsMaintenanceJobTests`, `ServiceTests/SuggestedRelationsTests`,
  `ServiceTests/RelationGraphTests`, `RelationSuggestionRulesTests`, `RelationGraphRulesTests`, `NotesInProcessTests`,
  `ClientWin.Tests/NoteEditorCtrlSuggestedRelationsTests`, `ClientWin.Tests/NoteGraphCtrlTests`.

## En el `Server`

- **Alarmas de una nota** (pestaña «Alarms» de la Web): se guardan al momento, como las tareas. Lectura para cualquier usuario con sesión;
  `GET api/notes/{id}/alarms/new` (valores de `Notes.NewMessageAsync`: usuario actual, activada, ahora, *Application info*), alta, cambio
  y borrado Staff+. Reglas en `KMessageDto.Validate`. Las fechas de las alarmas son la hora local del servidor.
- **Avisos de la Web** (`api/alarms`, Staff+): `POST check` consume las *Application info* vencidas del usuario y devuelve los avisos y
  cada cuántos segundos volver (`Alarms:AppInfoCheckSeconds`, 60; de 15 a 3600); `POST notices` da los datos actuales de los que guarda el
  navegador. **El servidor no guarda qué se ha avisado**: lo guarda el navegador.
- **Alarmas de correo** (`EmailAlarmsJob`, mesa ligera del motor, **con testigo**: un solo `Server` envía las de un repositorio): **se
  encienden y se programan en cada repositorio** (*Background jobs* › *Scheduled* › *Settings ...*), apagadas de serie;
  `Alarms:Email:Enabled` e `IntervalSeconds` ya no se leen (un aviso en el log, `LEGACY(email-alarms-config)`). Sin la sección `Email`
  (`Host`, `FromAddress`) espera con su motivo (`IKntJobCondition`) y no consume nada. Consume las de todos los usuarios y envía cada una
  con `KntAlarmEmail`; si el SMTP falla, la alarma queda como estaba; un usuario sin correo es un fallo definitivo. **Si se encienden,
  desactiva «Process Email alarms» en las Opciones de `ClientWin`** (si no, envían los dos, aunque cada alarma una sola vez).
  `SendDueAlarmsAsync` es una vuelta de todos los repositorios, pública para los tests (`AlarmsInProcessTests`).
- **Editar un recurso** (`PUT api/notes/resources`): uno que existe solo cambia su descripción y su orden; no se reenvía el fichero
  (`ResourceInfoDto` solo exige `ContentBase64` a uno nuevo) y se conservan el fichero y el contenido en la BD. El alta en base64 (`POST
  api/notes/resources`) sigue para los ficheros pequeños.
- **Documentos**: PDFium dibuja las páginas en el `Server`; en un sistema donde no carga, las páginas dan un error claro y lo demás sigue.
  Miniatura de una foto: `GET api/resources/{id}/thumbnail` (`AiImageReducer`, lado 320, nunca de una nota del sistema), dibujada como
  `data:`.
- **Notas trazadas**: `GET api/notes/{id}/tracenotes` da las dos direcciones (`NoteTraceNotesDto`), resueltas con `TraceNoteRows` de
  `KNote.Reports` (las mismas filas que `ClientWin`). En la Web **una relación se guarda al momento** (`Guid.Empty` = nueva; en `ClientWin`
  con la nota). `Service` rechaza una nota trazada consigo misma y una relación repetida. Un tipo en uso no se borra (la clave ajena). Sin las
  sugerencias de KNote (ver «Relaciones de KNote»).
- **Calendario y panel de tareas**: las fechas de las alarmas son la hora del servidor; el «hoy» del panel lo manda el navegador (`Today`);
  las descripciones de las tareas pasan por `UtilUpdateResourceInDescriptionForRead`.

## En la Web (`Client/Pages/Notes`)

- **Editor** (`NoteForm`, en su ventana; `NoteEdit` es el caso de uso): la ruta de la carpeta la da `Server` (`IStore.Folders.GetPathAsync`,
  la misma de `ClientWin`; se vuelve a leer si la nota cambió de carpeta). El bloqueo del contenido va en `ContentType` (JSON con
  `DescriptionBlocked`): bloqueado, la descripción solo se ve. Las pestañas de recursos y tareas se cargan al abrir y otra vez si cambia
  `NoteId` (`OnParametersSetAsync`, p. ej. tras «Save and new»). `NoteEdit` oye `KntWindows.NoteSaved` y, si es su nota, solo avisa (ni
  bloquea ni mezcla).
- **Recursos** (`NoteKResources`, `NoteResourceEditor`, `NoteResourceViewer`): al editar solo cambian la descripción y el orden; el fichero no
  se reenvía. Subir: `InputFileUpload` no lee el fichero (solo una imagen pequeña para verla); lo envía `IStore.Notes.UploadResourceAsync`
  con `js/kntUpload.js` (`XMLHttpRequest`, token, progreso, `cancel`), hasta `ResourceFileRules` (200 MB). El visor: texto en un `iframe` con
  `sandbox` (un fichero de texto puede ser HTML); los demás tipos, «Open in a new tab» en la ventana principal (la de la nota es emergente). El
  tipo sale del MIME o de la extensión (`KntFileTypes.KindOf`: `ClientWin` solo guarda el de unos pocos). La lista
  (`api/notes/{id}/resources`) no trae los ficheros: las imágenes se ven por su URL.
- **Tareas** (`NoteKTasks`, `NoteTaskEditor`): título con `NoteTaskDto.GetTopic` (el mismo de `ClientWin`); una tarea nueva es del usuario,
  prioridad n+1 y empezada ahora, y al resolverla sin fecha de fin se pone la actual, como en `ClientWin`. Paneles con `KntPaneSizes`
  (`KNoteNoteTasksPanes`).
- **Alarmas** (`NoteKMessages`, `NoteMessageEditor`) y **notas trazadas** (`NoteTraceNotes`, `NoteTraceNoteEditor`): **se guardan al momento**
  (la nota tiene que estar guardada): el diálogo recibe `Save` y solo se cierra si `Server` acepta, para no perder lo escrito si `Service`
  rechaza (p. ej. una relación repetida). Una alarma nueva la pide a `Server` con sus valores por defecto (`IStore.Notes.NewAlarmAsync` →
  `Notes.NewMessageAsync`). Textos de alarmas en `Shared/KntAlarmTexts`. Las trazadas se vuelven a leer cada vez que se abre la pestaña (cambian
  desde la otra nota); la otra nota se elige con `KntNotePicker` → `KntNoteSelector`, un `RadzenDataGrid` paginado en el servidor (**no
  `NotesGrid`**: su virtualización no va bien en un diálogo). Los tipos están en `Pages/TraceNoteTypes`.
- **Avisos de alarmas** (`AppStoreService/AlarmNotices`, `KntAlarmNoticesButton`/`Panel`, `js/kntAlarms.js`): `MainLayout` lo arranca para un
  Staff+ (`StartForUserAsync`) y lo para al cerrar sesión; `KntWindowLayout` no. Consulta `IStore.Alarms.CheckAsync` cada `CheckSeconds` del
  servidor con `notifyErrors: false`. Los avisos se guardan en `localStorage` (`KNoteAlarmNotices:{RepositoryId}:{usuario}`: solo
  `KMessageId` y cuándo); lo demás se pide al arrancar (`GetNoticesAsync`, que olvida los que ya no son avisos). Las pestañas se enteran
  por el evento `storage` (`watchStorage`). Notificación del sistema si la app no está en pantalla y se permitió; si no, una de Radzen
  (`AlarmNotices.Arrived`). Abrir la nota del aviso, en el mismo clic (`KntWindows.OpenEditAsync`).
- **Citas `#123`**: `ViewMarkdown` las enlaza (`NoteCitationLinker` con la marca del repositorio, `LinkCitations`, apagado en el chat room); el clic lo oye
  `js/kntWindows.js` (`listenNoteLinks`, fase de captura, antes que Blazor) para abrir la ventana en el mismo clic.
- **Calendario de alarmas y panel de tareas** (Guest+, solo lectura):
  `Notes/NotesAlarmsCalendar` (`RadzenScheduler` con `ShowHeader="false"`; la vista con `SelectView`, porque `SelectedIndex` solo fija la
  inicial; cada `LoadData` pide el rango visible con `KntLatestRequest`; estilos en `AppointmentRender` con variables del tema) y
  `Notes/NotesTasksPanel` (la ventana se manda con el hoy del navegador; páginas de 40 por columna; indicadores de `TaskPanelRules`, no
  propios; `localStorage` `KNoteTasksPanelWindow`). Las tareas y las alarmas se guardan al momento en `NoteForm`, no con la nota: al
  guardar o borrar una, `KntWindows.NotifyNotePartChangedAsync` avisa a las demás ventanas (`NotePartChanged`, otro `BroadcastChannel`;
  no `NoteSaved`, que haría decir a otro editor de la misma nota que «cambió en otra parte»). Las dos páginas lo oyen (y `NoteSaved`) y
  vuelven a leer **siempre**, como **Refresh**: si el cambio entra o sale del periodo o de los filtros solo lo sabe el `Server`. Al volver a
  leer conservan el sitio (el panel pide `PageSize` = las tareas que muestra la columna más larga, lo de «Load more», hasta el límite de
  200) y la selección: con los datos del periodo si está en él; si no, con los de su nota (`GetNoteTasksAsync`/`GetAlarmsAsync`,
  combinados con `GetSimpleDto`/`SetSimpleDto`) y el aviso de fuera del periodo; borrada, nada seleccionado. Lo que cambia otro navegador
  u otro usuario no avisa (no hay notificación del `Server`).

## En ClientWin

- **Alarmas** (`MessagesManagementCtrl`): su temporizador (`General.AlarmSeconds`) encola un trabajo `DesktopAlarms` (mesa ligera,
  `Store.Jobs.RunAsync`) que consulta fuera del hilo de la UI (`GetAlarmNotesIdAsync` por tipo: PostIt, Email, KntScript; las *Application
  info* con `ConsumeDueAlarmsAsync`, `DueNoteIdsAsync`); al terminar, en el hilo de la UI, se lanzan los eventos que abren las ventanas. El
  autoguardado espera mientras tanto. `Store.AddServiceRef` pone `Store.Jobs.Host` en cada servicio como `JobHost` (para anotar «Alarm
  notices»). Las de correo (`KNoteManagementCtrl.SendEmailAlarm`) usan la cuenta SMTP de las Opciones y `KntAlarmEmail`.
- **«Process Email alarms»** (`NotificationsConfig.ProcessEmailAlarms`, activada por defecto, también en un fichero anterior a ella): decide
  si esta instalación envía las de correo; se desactiva cuando las envía el `Server`, que entonces las encuentra vencidas. **Va en
  `NotificationsConfig` y no en `EmailConfig`**, que el `Server` también lee de su sección `Email`.
- **HTML, Mermaid y citas**: ver `ClientWin-UI.md`. Al pasar una nota HTML a Markdown (`UtilHtmlToMarkdown`, ReverseMarkdown), los colores y
  fuentes dados con `style` se pasan antes a `<font style>` (`Service/Core/KntHtmlStylesForMarkdown`), que el conversor conserva.
- **«Undo» del editor** («Discard the unsaved changes», `NoteEditorCtrl.DiscardChangesAsync`): pregunta y **vuelve a leer la nota**
  (`LoadModelById`; una nueva vuelve a quedar en blanco en su carpeta con `NewModelCoreAsync` y un solo `RefreshView`): las tareas,
  recursos, alarmas, relaciones, atributos y el tipo se editan sobre el mismo objeto en memoria, así que repintarla no deshacía nada. El botón
  se activa con cualquier cambio (`NoteEditorForm.MarkUnsaved`) y se desactiva en `ModelToControls` y tras un guardado correcto (también el
  autoguardado, `RefreshViewOnlyRequiredCtrl`). Tests en `NoteEditorCtrlDiscardChangesTests`.
- **`ModelToControls` olvida la carpeta elegida a mano** (`_changedFolder`): era de la nota mostrada antes y, tras restaurar una versión de
  otra carpeta, guardar la devolvía a la elegida.
- Recursos: hasta 200 MB (`ResourceFileRules.SizeError` al elegirlos).
