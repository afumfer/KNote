# Trabajos en segundo plano (el motor de trabajos)

Especificación: `C:\Dev\KNote-Atlas\03-Trabajos.md` (el diseño en palabras sencillas, § 0 de `03-Etapa-3-Motor-de-trabajos.md`) y,
para el mantenimiento, `03-Etapa-3a.md`. **Es de KNote, no de KNote Atlas**: un solo motor, `Service/Jobs/KntJobEngine`, común al
`Server` y a `ClientWin`. **Un trabajo nuevo de fondo es un `IKntJob` registrado en el motor, nunca un temporizador o un `Task.Run`
propio.**

## Piezas (`Service/Jobs/KntJob.cs`, tipos y DTO en `Model/Jobs`)

- `IKntJob` (`Kind`, `Traits`, `DefaultSettings`, `RunAsync`); `KntJobTraits` (ámbito repositorio o instalación, mesa, urgencia, si
  necesita testigo, si es periódico, en qué hosts, si corre al abrir un repositorio, `RunOnOpen`); `KntJobContext` (el `IKntService`,
  los ajustes, lo pedido, `Cancel`: parar ya; `Yield`: parar tras la unidad conservando lo hecho y devolver `MoreWork`; `Report`);
  `KntJobOutcome` (con las notas que tocó); `KntDelegateJob` (un trabajo hecho con una función); `KntInstallationId`.
- `IKntJobHost`: lo que pone cada host (la instalación, sus repositorios, el servicio con que corre cada trabajo y su `ReleaseService`,
  `AutomaticWork`, `CannotRun`). `IKntJobCondition`/`IKntJobServiceCondition`: un trabajo que dice él mismo por qué no puede correr
  aquí (la segunda, asíncrona, la pregunta el motor al releer ajustes y estado).

## Reglas puras (`Model/Core`)

- `JobScheduler.Next`: dos mesas, `Ai` y `Light`, un trabajo a la vez en cada una; urgencia `Interactive` > `Maintenance` > `Idle` y
  dentro el orden de llegada; un `Maintenance`/`Idle` cede ante uno más urgente de su mesa o ante una persona usando el modelo en la
  mesa `Ai`; un `Interactive` nunca cede.
- `JobScheduleRules`: cada N minutos o a una hora (la ejecución perdida, una vez), ventana que puede cruzar la medianoche, días; horas
  locales. **La ventana solo va con «cada N minutos»**: con «cada día a las» no se guarda, `JobScheduleDto.GetErrorMessage` rechaza una
  hora con ventana y unos ajustes antiguos con las dos no la usan (`JobScheduleDto.Effective`).
- `LeaseRules`: el testigo (pegajoso, 10 min; nadie toma uno vigente; al caducar el `Server` lo toma al momento y la app de escritorio
  espera 2 min más; 30 s de margen entre relojes; se renueva pasada la mitad, `NeedsRenewal`; `FreeFor` dice hasta cuándo es de otro).
- `JobPanelRules` (qué muestra *Now*, el indicador: un trabajo cuenta tras 2 s en marcha; quién cancela: quien lo pidió o un Admin;
  `ScheduledRefresh`, 30 s), `JobScheduledRules` (las filas de *Scheduled*; `Merge` no guarda un trabajo que queda como sus valores de
  serie ni toca los de otras instalaciones), `JobSettingsEdit` (el editor de las dos apps), `JobLogRules` (el registro) y `JobTexts`
  (textos en inglés).

## El motor (`KntJobEngine`)

- `Register`, `Start`/`StopAsync` (parar cancela la cola, espera lo que corre y suelta los testigos), `Enqueue` (lo pide una persona; uno
  como mucho por repositorio, tipo y dueño), `EnqueueAutomatic` (lo lanza KNote: «KNote» en el panel, solo un Admin lo cancela), `RunNow`,
  `Nudge` (se aplaza con cada empujón), `Cancel`, `PersonUsingModel()` (un `IDisposable` por turno del asistente), `Snapshot`/`Get`/
  `CompletionAsync`, `RefreshAsync` (relee los ajustes al momento) y el evento `Changed` (llega en los hilos del motor; el progreso ≤ 4/s).
- `TickAsync` cada 30 s: periódicos de cada repositorio con ajustes y estados releídos cada 2 min, testigos, cola, empujones y latido.
- **Cada trabajo corre en su tarea (`ConfigureAwait(false)`), nunca en el hilo de quien llama**; una excepción es un `Failed` y la cola
  sigue. El reloj es un `TimeProvider` (`KntJobEngineOptions.Clock`).
- **Una ejecución sin nada que hacer no escribe en la base de datos.**
- `MaxItems` no limita el trabajo, solo lo parte (`MoreWork` vuelve al final de la cola); no está en el editor, que lo conserva.

## La tabla de trabajos (`SystemValues`, ámbito `JOBS`, protegido entero)

- `SETTINGS` (`JobsSettingsDto`) con `IKntService.Jobs` (`KntJobsCommands.cs`: `GetSettingsAsync`/`GetStatesAsync` Guest,
  `SaveSettingsAsync` Admin, validados y anotados en el historial).
- `STATE:<tipo>` (`JobStateDto`: última ejecución, próxima, testigo, progreso del latido): **solo lo escribe el motor**
  (`Service/Jobs/KntJobsState`, interno) con la escritura condicional `IKntSystemValuesRepository.TryReplaceAsync` (comparar y
  sustituir: de dos a la vez gana uno), y **nunca se anota**. Lo que pide una persona no se guarda.

## El registro (filas `Job` de `KLogs`)

- El motor anota cada ejecución de un repositorio **al terminar, antes de cambiar su estado** (`KntHistory.NoteJobRunAsync`), con el
  servicio con que corrió; nunca hace fallar el trabajo (un error va al log). `EntityId` = `JobLogRules.JobId(tipo)`, acciones
  `Ran`/`Failed`.
- Se anota lo que hizo algo o falló, nunca «nada que hacer» (`IsNoted`). Las de un día, una instalación y un usuario van en una fila
  (`CanGroup`, `Add`): **la fila de una ejecución es la más reciente del día de su instalación y su usuario** (`RowToGroupWith`, con
  `GetRowsSinceAsync`), no la última del trabajo: en un `Server` se intercalan. Un fallo abre la suya.
- Las notas las da cada trabajo (`KntJobOutcome.Notes`; los de KNote Atlas con `Service/Jobs/KntAtlasOutcomes`), con número y tema, solo
  las que existen y no son del sistema.
- Retención: `HistoryRetentionDto.JobLogDays` (90 por defecto, 0 a 3.650; 0 no anota nada), aplicada por la purga diaria.
- Se ven en «Repository changes» para cualquier usuario («Background jobs») y en la pestaña *Log* del panel. Los avisos *Application info*
  entregados también son filas `Job` («Alarm notices»), anotadas por el comando que los consume.

## Trabajos de KNote

- **`HistoryPurgeJob`** (mesa ligera, con testigo, a las 03:00 y al abrir cada repositorio sin esperar el testigo): vacía la papelera,
  aplica la retención a todas las notas y borra las filas `Job` antiguas. **Ningún host vacía la papelera de forma síncrona al abrir un
  repositorio.**
- **Alarmas**: `EmailAlarmsJob` del `Server` (mesa ligera, con testigo; **se encienden y se programan solo en el repositorio**, apagadas
  de serie) y `DesktopAlarms` de `ClientWin`.
- **`IndexRefreshJob`** (mesa `Ai`, uno por repositorio): la puesta al día del índice que pide una búsqueda (`IKntIndexRefresher` de cada
  host).
- **Trabajos de KNote Atlas** (índice, recursos, resúmenes): trabajos de la mesa `Ai` con sus fachadas (`KntAtlasJobs` en el `Server`,
  `SemanticIndexJob`/`ResourceProcessingJob`/`DocumentProcessingJob` en `ClientWin`). Pasan su progreso al motor
  (`Model/Core/AtlasJobProgress`); la puesta al día del índice tras un resumen, una traducción o los recursos es de KNote
  (`EnqueueAutomatic`) y su estado dice por qué. Uno de cada tipo a la vez; los de otro tipo esperan en la cola de la mesa.
- **Varios resúmenes por usuario** (resúmenes extendidos, traducciones y resúmenes de un periodo), uno tras otro: regla pura
  `Model/Core/DocumentProcessRules` (`RunKey`: la petición entera; la misma petición es la misma ejecución; `MaxPerUser` 5 en cola o en
  marcha por usuario y repositorio; `KeepFinished` 20; `ForDocument`/`ForPeriod`: qué sigue cada ventana). La estimación dice cuántos
  hay delante.

## Mantenimiento (KNote Atlas 3a)

- **`IndexMaintenanceJob`** (`Service/Jobs`, mesa `Ai`, `Maintenance`, con testigo, periódico, apagado de serie, cada 15 min, 50 notas):
  cada ejecución pasa por `SemanticSearch.MaintainIndexAsync` (Staff), que **solo trabaja con el trabajo encendido y el testigo de esta
  instalación** (`IndexMaintenanceJob.CannotMaintainAsync`), dentro de `KntAuthorizationBypass`. Condición: el modelo de embeddings del
  repositorio resoluble aquí y, en `ClientWin`, Staff en ese repositorio. **Empujón**: marcar o crear una nota llama a
  `IKntIndexRefresher.Nudge` (5 min, cada cambio lo aplaza). **Con el mantenimiento activo** (encendido y su testigo vigente, de
  cualquier instalación) la búsqueda, las parecidas y «Talks about…» **no piden** la puesta al día y dicen quién la hará
  (`IndexMaintainedBy`, `JobTexts.Maintainer`), y la puesta al día tras un resumen pasa a ser un empujón si el testigo es de aquí, o nada.
- **`ResourcesMaintenanceJob`** (`Ai/Jobs`, en `KNote.Ai`: necesita un modelo de chat; lo del `Service` en `Service/Jobs/ResourcesMaintenance`;
  mesa `Ai`, `Idle`, con testigo, apagado de serie, cada 30 min entre 01:00 y 06:00, 20 recursos): el lote de «Process pending resources»
  (`AiResourceProcessor.ProcessAsync(..., maintenance: true, yield)`), cediendo **entre dos recursos**, nunca con las descripciones de
  personas, por `PrepareMaintenanceAsync`/`SaveMaintenanceRunAsync` (solo con el trabajo encendido y el testigo aquí,
  `KntJobsState.CannotMaintainAsync`). **El modelo es el LLM recomendado del repositorio y solo ese** (sin reserva); si no ve imágenes,
  solo documentos.
- **`RelationsMaintenanceJob`** («Suggested relations», KNote Atlas 3b; `Service/Jobs`, mesa `Ai`, `Maintenance`, con testigo, periódico,
  apagado de serie, cada 15 min, 100 notas): cada ejecución pasa por `Relations.MaintainAsync` (Staff), que solo trabaja con el trabajo
  encendido y el testigo aquí (`RelationsMaintenanceJob.CannotMaintainAsync`), dentro de `KntAuthorizationBypass`
  (`Service/Core/KntRelationsMaintainer`). **Sin condición de modelo**: lee los vectores guardados (`KntSemanticIndexCache`); sin índice,
  solo menciones. En `ClientWin`, Staff en el repositorio. **Empujón**: el mismo `IKntIndexRefresher.Nudge` del guardado, con **6 min**,
  detrás del índice (B24). Notas de cada ejecución: la primera pasada recorre todas por su número (hasta su límite en cada una, `MoreWork`
  hasta terminar); después, las cambiadas desde la marca (historial e índice, la más antigua primero) y 25 de la rotación. Estado en
  `AI/AI_RELATIONS_STATE` (`KntRelationsState`, nunca anotado): la marca (5 min antes del inicio de una ejecución que las hizo todas, o el
  último cambio hecho si se cortó, B25), el cursor de la rotación y el índice de las `@Similar` (otro índice: se borran todas y empieza de
  nuevo). Cede entre notas. Una ejecución que no cambia nada es `NothingToDo` (sin fila en el registro); la línea de las demás:
  «120 notes · Similar +34 −12 · Mentions +5 −1» (`RelationSuggestionRules.Line`).
- **`ScheduledSummariesJob`** («Scheduled summaries», KNote Atlas 3b; `Ai/Jobs`, lo del `Service` en `Service/Jobs/ScheduledSummaries`;
  mesa `Ai`, `Maintenance`, con testigo, periódico, **encendido de serie** (sin programaciones no hace nada ni escribe), cada 15 min): una
  programación vencida por ejecución (`MoreWork` si quedan), con el LLM recomendado del repositorio (su condición) y el correo de la
  instalación (`IEmailSender`; sin cuenta o si falla, la nota queda y el error se dice). No cede a mitad. En `ClientWin`, Staff en el
  repositorio. Detalle en `Atlas-documentos-y-resumenes.md`.
- **`KnowledgeMaintenanceJob`** («Knowledge base», KNote Atlas 5.3b; `Ai/Jobs`, lo del `Service` en `Service/Jobs/KnowledgeMaintenance`;
  mesa `Ai`, `Idle`, con testigo, periódico, apagado de serie, cada 30 min entre las 01:00 y las 06:00, 3 fichas por ejecución): cada
  ficha es una unidad (`NextCardToMaintainAsync`, y `AiKnowledgeWriter.WriteAsync` con `maintenance: true`: los comandos Staff que solo
  trabajan con el trabajo encendido y su testigo aquí); no cede a mitad de una ficha (cancelada, no se toca), sí entre dos (`MoreWork`). Con
  el LLM recomendado (su condición). Antes de las fichas, una vez al día, detecta las candidatas, sin IA (5.5a). La línea: «2 cards written ·
  1 updated · 1 archived · 4 new candidates». Detalle en `Atlas-conocimiento.md`.
- «Background work on this computer» (`IKntJobHost.AutomaticWork`; apagado en `ClientWin`, encendido en el `Server` y KNote Local):
  apagado, no se hace el trabajo automático de la mesa `Ai` (periódicos y empujones), pero sí lo que pide una persona y lo que KNote lanza
  tras su trabajo; la mesa ligera no cambia.

## Tests

`Tests/JobSchedulerTests`, `JobScheduleRulesTests`, `LeaseRulesTests`, `JobPanelRulesTests`, `JobScheduledRulesTests`, `JobLogRulesTests`,
`DocumentProcessRulesTests`, `RepositoryParityTests/SystemValueReplaceParityTests`, `ServiceTests/JobEngineTests` (trabajos falsos y un reloj
manual, `Tests/Helpers/JobEngineTestKit`; dos motores sobre la misma BD para el testigo), `ServiceTests/*Job*Tests`,
`InProcessIntegrationTests/JobsInProcessTests` y los de `ClientWin.Tests`. Los tests de la búsqueda usan `Tests/Helpers/TestIndexRefresher` y
`SemanticIndexFixture.RefreshAsync`. **Un test que mira la BD tras una ejecución espera a que termine** (estado `Scheduled` o
`CompletionAsync`): la anotación retrasa el final.

## Host del `Server` (`Helpers/KntJobs`, `KntJobsService`)

- Singleton y hosted service, dueño de un `KntJobEngine` con `ServerJobHost`; arranca y para con el `Server`. Registra `HistoryPurgeJob`
  (también tras `KntRepositories.ReloadAsync`), `EmailAlarmsJob`, `IndexRefreshJob`, `IndexMaintenanceJob`, `RelationsMaintenanceJob` y, desde `KntAtlasJobs`, los de
  KNote Atlas y `ResourcesMaintenanceJob` (con los proveedores de chat de `AiProvidersCatalog` e `IAiChatClientProvider`).
- `ServerJobHost`: los repositorios de `KntRepositories` (leídos en cada tic), un servicio por uso (sin usuario o el de quien lo pidió,
  origen `KNote`, con los modelos de embeddings y el lector de documentos; el motor lo libera y el host lo cierra), un id de instalación
  estable (el equipo y la carpeta de la app) y `AutomaticWork` = `Jobs:AutomaticWork` (por defecto `true`, leído cada vez).
- `ServerIndexRefresher`: el `IKntIndexRefresher` que `KntAddServices` pone en el servicio de cada petición (encola `IndexRefreshJob` con el
  usuario de la petición; `Nudge` empuja el mantenimiento y las relaciones sugeridas). `KntAddServices` pone también `IKntService.JobHost`.
- `KntAtlasJobs` es una **fachada** del motor (sus métodos de siempre; cada trabajo, uno de la mesa `Ai`); con el constructor de los tests
  tiene su propio motor. Cada trabajo crea **su propio** `IKntService` con el usuario que lo pidió. El índice y los recursos, uno por
  repositorio; los resúmenes, varios por usuario. Al terminar un resumen con nota, si el repositorio tiene índice, encola su puesta al día.
- Cada cambio de un trabajo va a la Web por `Hubs/JobsHub` (`/jobshub`, `[Authorize]`, un grupo por repositorio, token en `access_token`).
- `JobsController` (`api/jobs`): `GET` (lo que corre y espera en el repositorio de la sesión, `JobPanelRules.Now`, cualquier usuario),
  `POST cancel/{jobId}` (quien lo pidió o un Admin; de otro repositorio o que ya no está, 400), `GET scheduled` (cualquier usuario),
  `POST run/{kind}` («Run now», ProjectManager+; **solo un tipo de `KntJobEngine.PeriodicKinds`**, si no `JobTexts.NotRunHere`) y
  `GET`/`PUT settings` (Admin; rechaza un tipo desconocido, junta con `JobScheduledRules.Merge` y llama a `RefreshAsync`).
- `api/summaries/documents/runs` y `documents/cancel/{jobId}`: las ejecuciones de resúmenes del usuario en el repositorio de la sesión.
- Tests: `Tests/InProcessIntegrationTests/JobsInProcessTests`, `KntAtlasJobsTests`.

## En la Web

- **`AppStoreService/JobsHubClient`** (`IStore.JobsHub`): se conecta a `/jobshub` (`JobsHubContract`) con el token del `HttpClient`; lo
  arranca `MainLayout` para cualquier usuario con sesión. Lee `IStore.Jobs.GetNowAsync` al conectar, al reconectar y cuando un trabajo
  entra o sale; el progreso se aplica al llegar (`JobPanelRules.Apply`).
- **Indicador** `Shared/KntJobsIndicator` en la cabecera (la Web no tiene menú *Tools*) y **panel** `Shared/BackgroundJobsDialog` (`Large`,
  sin pie; sus pestañas con la mitad del padding, `BackgroundJobsDialog.razor.css`): *Now* (cancelar: quien lo pidió o un Admin, lo
  comprueba el `Server`), *Scheduled*, *Log*.
- **Lecturas del panel, una a la vez y otra al final si se pidió mientras tanto, nunca canceladas**: los cambios de un «Run now» llegan
  seguidos y cancelar abortaba los `fetch` (Visual Studio paraba la página en `http_wasm_abort`). *Scheduled* se relee cuando el hub trae que
  un trabajo programado empezó o terminó y cada `JobPanelRules.ScheduledRefresh` (30 s) mientras se ve, con `notifyErrors: false` y sin
  cambiar lo mostrado si falla. *Log* (`GetRepositoryChangesAsync` con `HistoryEntities.Job`, 7 días) se lee al abrir la pestaña
  (`OnTabChanged`), con «Refresh» y cuando un trabajo deja de correr.
- «Run now» (ProjectManager+, `KntAccess.CheckAsync`) y «Settings ...» (Admin, `Shared/JobSettingsDialog`, reglas de `JobSettingsEdit`, las
  mismas que `ClientWin`; valida con `ToSettings`). `SaveSettingsAsync` no pide el aviso genérico de `BaseService`: un aviso por acción.
- «This browser» del panel: la revisión de alarmas del navegador (`AlarmNotices`, evento `Checked`), que no es un trabajo del `Server`.
- **`AppStoreService/KntJobWatch`**: los diálogos que siguen un trabajo de KNote Atlas releen su progreso cuando el hub trae un cambio de un
  trabajo de la mesa `Ai`, uno a la vez y como mucho una vez por segundo; sin hub, cada 10 s.

## En ClientWin (`Core/DesktopJobs`, `Store.Jobs`)

- Creado con el `Store`, arrancado tras enlazar los repositorios (`Program`, en el hilo de la UI: sus eventos vuelven a él como `JobChanged`
  en `Store.Events`) y parado al cerrar (`Store.StopJobs`, 10 s como mucho).
- **`DesktopJobHost`**: los repositorios enlazados (leídos en cada tic), el servicio de su `ServiceRef` (nunca se cierra) y un id de
  instalación estable (equipo, usuario y carpeta de la app). Registra `HistoryPurgeJob` (al abrir cada repositorio y a las 03:00:
  **`ServiceRef` no vacía la papelera al construirse**), `IndexRefreshJob`, `IndexMaintenanceJob`, `RelationsMaintenanceJob` y `ResourcesMaintenanceJob`
  (apagados de serie), `ScheduledSummariesJob` (encendido, con la cuenta de Options › Email) y, como `KntDelegateJob`, los trabajos de KNote Atlas (mesa `Ai`) y las alarmas (mesa ligera).
- **«Background work on this computer»** (`GeneralConfig.BackgroundWork`, **apagado por defecto**) es `DesktopJobHost.AutomaticWork`:
  encendido, la app hace el trabajo automático de la mesa `Ai`; la purga y las alarmas corren siempre. El mantenimiento exige además Staff
  en su repositorio (`DesktopJobHost.CannotRun`).
- **`RunOwnAsync`**: la ejecución de cada ventana, con su propia cancelación (que el motor también cancela) y su aviso si se canceló en cola;
  `automatic` la encola como de KNote. Los trabajos de KNote Atlas son de la mesa `Ai`: uno lanzado mientras corre otro **espera en la cola**
  (`DesktopJobs.AiLaneBusy`), no se rechaza. `DesktopIndexRefresher` (`Store.IndexRefresher`) encola la puesta al día que pide la búsqueda
  y `Nudge` empuja el mantenimiento y las relaciones sugeridas con cada nota guardada; `SemanticIndexJob.Start(..., cause)` es un empujón si esta app tiene el testigo
  y nada si lo tiene otra instalación.
- **Panel** (`BackgroundJobsCtrl`, `[KntAuthorize(Guest, Application)]`, no modal, `Views/BackgroundJobsForm` en código; también el
  indicador de la barra de estado, `IViewKNoteManagement.ShowJobsIndicator`): *Now* se relee del motor en cada `JobChanged`. El indicador
  (`RefreshJobsIndicator`, `JobPanelRules.Running`) vuelve a mirar con un temporizador cuando el primero llega a 2 s, para no parpadear con el
  tic de las alarmas. *Scheduled* y *Log* se leen fuera del hilo de la UI (gana la última; *Scheduled* cada `ScheduledRefresh` sin mensajes
  si falla), cada uno de un solo repositorio, el de su combo (`ScheduledRepositoryId`, `LogRepositoryId`; al principio, el activo); en
  *Scheduled* van también, sea cual sea, el autoguardado y la revisión de alarmas (`DesktopJobs.LastAutoSave`, `LastAlarmsCheck`). «Run now»
  con `Store.Security.IsAuthorized` (ProjectManager+). «Settings ...» → `JobSettingsCtrl` (`[KntAuthorize(Admin)]`, modal,
  `Views/JobSettingsForm` en código): guardar junta con `JobScheduledRules.Merge` y llama a `KntJobEngine.RefreshAsync`. Listas con
  `KntListView` (ver `ClientWin-UI.md`).
- Tests: `BackgroundJobsCtrlTests`, `KntListViewTests`, `JobSettingsCtrlTests`, `OptionsModelTests`, `IndexMaintenanceDesktopTests`.
