# Historial de las notas y del repositorio

Detalle para trabajar en el historial. Especificación y decisiones: `C:\Dev\KNote-Atlas\03-Historial.md`.

## Modelo

- **Una sola tabla, `KLogs`**: una fila por cambio o por **sesión** (el mismo usuario, nota y origen en 10 minutos actualizan la
  última fila; el autoguardado deja una: `HistoryRules.CanGroup`), con quién (`UserName`), desde dónde (`Origin`,
  `EnumHistoryOrigin`), qué partes (`Fields`), el detalle (`ChangeDetails`, `NoteChangeDetailsDto`) y la línea legible en inglés
  (`RegistryMessage`, `Model/Core/NoteChangeDescriber`; el texto comparado por líneas con `LineDiff`).
- **La versión**: si el cambio tocó los datos propios de la nota (los mismos que deciden su fecha de modificación), la fila guarda
  **cómo estaba antes** (`PreviousContent`, `NoteVersionDto` en JSON). `PreviousContent` está **fuera del modelo de EF**: solo la
  leen `IKntHistoryRepository.GetPreviousContentAsync` y el escritor de cada ORM.
- **Un único punto**: `Service/Core/KntHistory`, que llaman los cinco comandos que escriben una nota (guardar, borrar,
  `PatchFolder`, `PatchChangeTags`); compara con lo guardado y da al repositorio un `KLogWriteDto`, que este escribe **en la misma
  transacción** que la nota y sus atributos: si no se puede anotar, no se guarda nada. Transacciones explícitas de la conexión
  (`BeginTransaction`): en Sqlite un `TransactionScope` no protege nada.
- Fechas al milisegundo (`HistoryRules.Timestamp`; Dapper las envía como `datetime2`).
- **Origen**: lo pone el host (`IKntService.HistoryOrigin`: `ServiceRef` Desktop, el `Server` Web, sus trabajos KNote) y lo
  cambia un ámbito (`KntHistoryOrigin.Begin`: el ejecutor de acciones y `create_task` del asistente, KntScript, el broker, los
  trabajos de `ClientWin`).
- Borrar guarda la última versión (la papelera, `DeletedNotesDays`). Después del cambio, sin hacerlo fallar, se aplican la
  retención de esa nota (`HistoryRules.CopiesToEmpty`) y la papelera (`KntHistory.PurgeDeletedNotesAsync`); la purga diaria
  (`HistoryPurgeJob`, al abrir el repositorio y a las 03:00) aplica la retención a todas.
- Retención: `SYSTEM/HISTORY_RETENTION` (`HistoryRetentionDto`, valores por defecto si no existe; también `JobLogDays`);
  `SYSTEM/HISTORY_START`, el día que empezó.
- **Nada de las notas que escribe KNote** (`KntConst.HistoryExcludedNoteTypeNames`).
- Las ejecuciones de los trabajos también son filas de `KLogs` (`EntityName` = `Job`; ver `Trabajos-en-segundo-plano.md`).

## Partes de una nota

- Tareas, recursos, alarmas y relaciones son filas **de su nota**, en la de su sesión, sin versión: `Model/Core/NotePartChangeDescriber`
  (qué cambió; la descripción anterior de una tarea hasta 4 KB; cómo se suman en una sesión, `MergeList`; añadido y quitado en la
  misma sesión no queda) y `NoteChangeDetailsDto.Tasks/Resources/Alarms/Relations`.
- Los comandos de cada parte comparan con lo guardado y pasan la fila al repositorio, que la escribe en la transacción de la parte
  (`ExecuteNotedAsync` en Dapper, `NotedAsync` en EF); una relación, una fila en cada nota. Un recurso «sustituido» es uno que llega
  con un contenido distinto del guardado. **Un comando nuevo que cambie una parte tiene que pasar su fila.**
- **No se anotan**: lo que escribe la IA en los recursos, el orden de un recurso, las relaciones `@DerivedFrom`, las ventanas, el
  estado de la nota, y lo que hace KNote dentro de `KntHistory.NotNoted()` (p. ej. el correo de una alarma que no se pudo enviar).
- Borrar una nota con sus partes (`KntHistory.DeletingNote`) no las anota sueltas: la fila `Deleted` dice cuántas tenía y cada nota
  relacionada anota que perdió la relación.

## Estructura del repositorio

- Carpetas, tipos de nota, atributos y sus valores, tipos de relación, usuarios y ajustes (`EntityName` = la entidad; los ajustes,
  `SystemValue` con un id fijo por ajuste, `HistoryRules.SettingId`), una fila por sesión, sin versiones:
  `Model/Core/StructureChangeDescriber` y `StructureChangeDetailsDto`.
- Los atributos se anotan en su transacción; el resto **justo después** (`KntHistory.NoteStructureAsync`,
  `IKntHistoryRepository.WriteAsync`): si no se puede anotar, el cambio se queda y el error va al log.
- **Nunca una contraseña ni un hash** (`StructureChangeDescriber.Password` solo dice cómo cambió); el correo de un usuario y el valor
  de un ajuste genérico, sin sus valores. El registro y «Olvidé mi contraseña», sin usuario en el servicio, se anotan con el del propio
  usuario. Lo que crea `KntSystemNotes` lleva el origen `KNote`. No se anotan el orden de las notas de una carpeta ni los estados que
  KNote escribe solo. **Un comando nuevo que cambie la estructura tiene que anotarlo.**

## Ver, comparar y restaurar

- `IKntService.History` (`KntHistoryCommands.cs`): `GetNoteHistoryAsync` (una página, la más nueva primero, 100 como mucho) y
  `GetNoteVersionAsync`: **la nota tal como quedó tras ese cambio** (`HistoryRules.VersionAfter`: la copia de la primera fila posterior
  que la tenga o, sin ninguna, la nota actual; si entre medias hay un cambio de sus datos propios sin copia, `Exact = false` y un
  aviso). Con los nombres resueltos, sin el script. `HistoryRules.WhenText` es el «cuándo» de las dos apps.
- `GetNoteComparisonAsync`: lo que hizo un cambio o esa versión frente a la nota actual (lo único posible si la copia ya no está);
  `HistoryRules.CanCompare`. La comparación la calcula `Model/Core/NoteComparer` (texto por líneas con `LineDiff`, resaltado por
  palabras con `WordDiff`): **las apps solo la dibujan**.
- `RestoreNoteVersionAsync` (Staff): **por el guardado de siempre** (`KntNotesSaveAsyncCommand` dentro de `KntHistory.Restoring`), con
  una fila `Restored` aparte (nunca se agrupa) con su copia; deshacer es restaurar la fila anterior. Solo filas
  `HistoryRules.Restorable`; lo que ya no existe (carpeta, tipo, atributo) deja lo actual y el resultado lo dice. Los editores guardan
  antes sus cambios.

## Notas borradas y retención

- `GetDeletedNotesAsync`/`RecoverNoteAsync` (Staff): la vuelve a crear **por el guardado de siempre** dentro de
  `KntHistory.Restoring`: el mismo id, su número si está libre, su carpeta o Home, su tipo, los atributos que existan, la fecha de su
  fila `Created`; sus partes no vuelven. `RemoveDeletedNoteAsync` (Admin) vacía sus copias y lo anota en una fila `Removed`.
- Una versión que ya no existe da `HistoryRules.VersionCopyNotKept`/`VersionNotInHistory`: las apps lo enseñan sin «Retry»
  (`IsPermanentVersionError`) y no ofrecen «See this version» donde no hay nada (`HistoryRules.CanSeeVersion`).
- Retención: `GetRetentionAsync` (Guest) y `SaveRetentionAsync` (Admin, validada, anotada con sus valores); antes de guardar, las apps
  avisan con `HistoryRules.RetentionReductions` y `RetentionApplies`.

## «Repository changes»

- `GetRepositoryChangesAsync` (Guest; `RepositoryChangesQueryDto` → `RepositoryChangesPageDto`): las filas cuyo último cambio está en el
  periodo, 100 cada vez, filtradas por entidad, acción, usuario y origen (por el índice de `LastDateTime`).
- **La estructura solo para ProjectManager o superior**: lo comprueba el comando (`GetCurrentUserRoleAsync`; el `Server` no aplica los
  roles de los comandos); para los demás, solo las notas y `StructureIncluded = false`. Una nota borrada no se recupera aquí: se abre
  «Recover deleted notes ...» con ella seleccionada. `HistoryRules.WhatText` y `ChangeKinds` son la columna y el filtro de las dos apps.
- **El estado de cada línea** (también en la pestaña «History»): regla pura `Model/Core/HistoryRowStates` (`ForChange`, `ForNoteHistory`),
  con su tono, texto y leyenda comunes a las dos apps; el `Service` lo da en cada página (`States`) y `CanRecover` (Staff+).

## Tests

`Tests/LineDiffTests`, `NoteChangeDescriberTests`, `NotePartChangeDescriberTests`, `StructureChangeDescriberTests`, `NoteComparerTests`,
`HistoryRulesTests`, `HistoryRowStatesTests`, `RepositoryParityTests/HistoryParityTests`, `ServiceTests/*History*`, `RepositoryChangesServiceTests`,
`InProcessIntegrationTests/HistoryInProcessTests`. La medida: `Pruebas-IA-y-medidas.md`.

## En el `Server` (`HistoryController`, `api/history`)

Lecturas para cualquier usuario con sesión (los comandos son Guest). La versión pasa su descripción por
`UtilUpdateResourceInDescriptionForRead`, como al leer una nota; la comparación no (el texto como se guarda: no se dibuja). Restaurar y
recuperar: `Admin, Staff, ProjectManager`; borrar del todo y guardar la retención: `Admin`. «Repository changes» (`POST changes`, `changes/users`):
**la estructura la deja fuera el comando**, porque el `Server` no aplica los roles de los comandos. Tests: `InProcessIntegrationTests/HistoryInProcessTests`.

## En la Web (`IStore.History`)

- **Pestaña «History» de `NoteForm`** (`NoteHistory`, la última): se lee al mostrarla (`KntLatestRequest`). `NoteVersionDialog`,
  `NoteCompareDialog` (dibuja la comparación del `Server`, palabras cambiadas en `<mark>`). «Restore» → `NoteForm.RestoreVersion` →
  `NoteEdit.RestoreVersionAsync`: guarda antes (si no puede, no restaura), restaura, relee y avisa a las otras ventanas.
  **`RestoreVersionAsync` llama a `StateHasChanged`**: lo invoca un delegado, no un `EventCallback`, y sin eso no se veía la nota restaurada.
- **Menú «Utils»** (`Notes/NotesUtilsMenu`, en las tres páginas de notas, nunca en el menú lateral; rol con `KntAccess`):
  `DeletedNotesDialog` y `RepositoryChangesDialog` (filtros con `KntLatestRequest`; se cierran con `true` si se recuperó alguna y la página
  relee su lista, `Changed`). Una fila de trabajo abre sus notas con `Shared/JobNotesDialog` (`JobLogRules.NotesToOpen`).
- **Estados de las filas**: `Shared/KntHistoryState`, `KntHistoryStates.PaintCell` en `CellRender` (sombra interior translúcida con
  `--knt-history-amber`/`-orange`/`-grey`, para que la fila seleccionada se siga viendo) y `KntHistoryStatesLegend`. Las dos listas **sin
  rayado** (el gris de las pares se confundía con «Only noted») y **con ancho mínimo de `.rz-grid-table`** (Radzen usa `table-layout:
  fixed`: la única columna sin ancho quedaba casi a cero y las filas tan altas que la lista parecía vacía).
- `RepositoryChangesDialog` usa `KntDialogFrame Fill`: solo la lista tiene scroll (`knt-changes-layout`, el grid con `height: 100%` en un
  hueco `flex: 1`).
- **Retención**: pestaña «History» de `Admin` (`Notes/HistoryRetentionSettings`, `KntSections.HistoryRetention`), también `JobLogDays`.

## En ClientWin

- **Pestaña «History» de `NoteEditorForm`** (creada en código, `CreateHistoryTab`, icono `KntIcon.History`): `NoteEditorCtrl.GetHistoryAsync`,
  leída al mostrar la pestaña y tras guardar con ella abierta (gana la última). `NoteVersionCtrl` (incluido) con `NoteVersionForm`: la
  descripción en un `KntEditView` con las reglas de la nota, que arranca en `OnShown`. `NoteCompareCtrl` (incluido) con `NoteCompareForm`:
  la comparación del `Service` como HTML (`NoteCompareCtrl.Html`: **todo texto escapado**, sin scripts).
- **Restore**: solo en la ventana propia del editor (`NoteEditorCtrl.CanRestoreVersions`: `EditMode` y no consulta).
  `RestoreVersionAsync` pregunta, guarda antes con `SaveModel` (si no puede, no restaura), restaura, recarga (`LoadModelById` +
  `OnSavedEntity`, que avisa a las listas) y muestra los avisos.
- **Notas borradas**: *Edit* › «Recover deleted notes ...» (creado en código en `KNoteManagementForm`) → `DeletedNotesCtrl`
  (`[KntAuthorize(Staff)]` en el repositorio seleccionado, modal). **Cambios del repositorio**: *Edit* › «Repository changes ...» →
  `RepositoryChangesCtrl` (`[KntAuthorize(Guest)]`, modal; filtros con la última petición ganando; `CanRecover`, `DeletedNoteOf`). Las filas
  de trabajos abren sus notas con `Controllers/JobNotesOpener` (`IViewJobNotesChooser.ChooseJobNote`, `Views/JobNotesForm`).
- **Estados**: columna «State» (`StateText`), color de fila `Utils/HistoryRowColors` (con su versión oscura) y `Views/HistoryStatesLegend`.
- **Retención**: pestaña «History» de *Edit repository properties* (`RepositoryEditorForm.CreateHistoryTab`, solo en modo `Management`, que
  pide Admin), guardada con «Accept» tras el aviso de `HistoryRules.RetentionReductions`.
- Tests: `NoteVersionCtrlTests`, `NoteCompareCtrlTests`, `DeletedNotesCtrlTests`, `RepositoryChangesCtrlTests`.
