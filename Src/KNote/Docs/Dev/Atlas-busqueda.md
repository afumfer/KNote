# KNote Atlas: índice semántico y búsqueda por significado

Especificación: `C:\Dev\KNote-Atlas\03-Etapa-0.md` (y la etapa 4 para los recursos). Comandos en `IKntService.SemanticSearch`
(`KntSemanticSearchCommands.cs`, `KntSemanticSearchEvaluationCommands.cs`).

## Modelos

- **Modelos del repositorio** (`RepositoryAiModelsDto`: modelo de embeddings, dimensiones, instrucción de consulta y LLM recomendado),
  en `SystemValues` ámbito `AI` (`IKntSystemValuesService.Get/SaveRepositoryAiModelsAsync`, Guest / Admin). Claves protegidas.
- **Dónde corre cada modelo lo dice cada instalación** (sus proveedores de embeddings, `AiProviderRef.Kind = Embeddings`).
  `Service` recibe el resolvedor en `IKntService.EmbeddingGenerators` (nulo = sin embeddings), común a los dos hosts:
  `AiEmbeddingGenerators` de `KNote.Ai` sobre la lista de proveedores (`AiEmbeddingGeneratorFactory`: Ollama y OpenAI; Anthropic no tiene).

## Fragmentos (tabla `NoteChunks`, `IKntSemanticIndexRepository` en Dapper y EF con paridad)

- `Model/Core/NoteChunkBuilder` (regla pura) parte cada nota en un fragmento de datos (tema, tipo, carpeta, etiquetas, atributos,
  recursos), los de su texto por apartados de Markdown (limpio con `NoteTextCleaner`), uno por tarea, uno por recurso con descripción y
  uno `ResourceText` por página o grupo de páginas de un documento (con `Page`).
- Cada fila lleva su vector (`EmbeddingVector`, float32), su `ContentHash` (un vector se reutiliza si el texto no cambia) y la clave del
  índice (`RepositoryAiModelsDto.GetIndexKey()`: el modelo o `modelo@dimensiones`); conviven índices de varios modelos y un Admin borra
  los que no son el actual.
- **El índice contiene todas las notas salvo las de los tipos del sistema**: los permisos se aplican al buscar.

## Indexado (`Service/Core/KntSemanticIndexer`, independiente del host)

- Con progreso y cancelación entre notas; lo hecho se conserva. *Crear / actualizar* (las notas pendientes) y *rehacer* (todos los
  vectores, mientras la búsqueda sigue con los anteriores): Admin. *Poner al día* (`RefreshPendingAsync`: 50 notas o unos 10 s, nada si
  hay otra ejecución en marcha): Guest. Estado en `AI_INDEX_STATE` (`KntSemanticIndexState`).
- **La búsqueda nunca indexa dentro de la petición**: la búsqueda, las parecidas y «Talks about…» buscan con los vectores que hay y
  **piden** la puesta al día al host (`IKntService.IndexRefresher`: el `IndexRefreshJob` del motor), solo si hay pendientes que ella
  puede hacer (`SemanticIndexTexts.NeedsRefresh`), y lo dicen (`IndexBeingUpdated`): las apps ofrecen «Search again» al terminar. Sin
  pedidor (KntScript, tests) solo informan. Con el mantenimiento del índice activo no piden nada (ver
  `Trabajos-en-segundo-plano.md`). No se pide si la búsqueda solo se vuelve a mostrar (`BringIndexUpToDate = false`).
- Una nota que falla se reintenta en la siguiente ejecución; las puestas al día rápidas la dejan tras `MaxFailuresPerProcess` (3)
  fallos en el proceso; *crear / actualizar* y *rehacer* la intentan siempre (`RetryFailedNotes`) y dan su error.
- Vectores en lotes de 32 fragmentos (`EmbeddingBatchSize`) y las filas de una nota sustituidas al final; las puestas al día rápidas
  dejan para la indexación completa las notas con más de 64 fragmentos por calcular (`QuickRefreshMaxChunks`). **Ollama** pide los
  vectores con un `HttpClient` de 10 minutos (`AiEmbeddingGeneratorFactory.OllamaTimeout`): con los 100 s por defecto, un lote sin GPU
  fallaba.
- **Marcar**: los comandos que cambian una nota (guardar, carpeta, etiquetas, recursos, tareas) y los que cambian su fragmento de datos
  sin tocarla (renombrar o mover una carpeta, renombrar un tipo o un atributo) llaman a `MarkStaleAsync`; un fallo al marcar no hace
  fallar el guardado. **Un comando nuevo que cambie lo que se indexa de una nota tiene que marcarla.**

## Búsqueda (`SearchAsync`)

- **Palabras y significado son excluyentes**; la de palabras no cambia (código, paginación y API). Por palabras, opciones
  `SearchInResources`/`SearchInNoteTasks` (`LIKE` sobre descripción y texto de los recursos, también al contar; `ResourcesExcludedNoteTypeIds`
  lo pone el `Service`).
- Por significado, sin paginar: las 100 notas más parecidas desde 0,45 (`Model/Core/SemanticSearchRules`), entre todas o entre las del
  filtro (`NotesFilterDto.MeaningText`, «Talks about…»). Vectores de `KntSemanticIndexCache` (por BD y clave, con delta por marca de
  agua y 5 min de margen); `KntSemanticSearcher` es lo común de búsqueda y parecidas; el vector del texto buscado se guarda por
  generador (`KntQueryVectorCache`, 32 textos). El resultado (`NoteSearchHitDto`) lo muestran las listas de siempre; `NoteListSorter`
  ordena en memoria como el repositorio.
- Sin modelo, sin su generador o sin índice: un error claro. **Una búsqueda no crea el índice.**
- **Fotos y documentos**: `SemanticSearchRequestDto.ResourceKind` (`All`, `Photos`, `Documents`); con `All`, el fragmento de un recurso
  dice cuál y su página; con los otros, `SemanticSearchRules.RankResources` y `SemanticSearchResultDto.Resources` (`ResourceSearchHitDto`).
  Nunca los recursos de las notas del sistema.
- **Notas parecidas** (`GetSimilarNotesAsync`): `SemanticSearchRules.RankSimilar`, desde 0,60, 10 como mucho, sin las ya relacionadas
  (por una persona o `@DerivedFrom`) ni las descartadas (`KntRelationTypes.PairedNoteIdsAsync`); lo común con el grupo «Suggested by KNote»
  (que las usa con el trabajo apagado o la nota pendiente) está en `KntSemanticSearcher.SimilarNotesAsync`;
  «Possible duplicate» desde 0,95. Al vuelo; solo esa nota se pone al día.
- **Parecidas guardadas** (KNote Atlas 3b, `@Similar`): el trabajo «Suggested relations» guarda las 5 primeras de cada nota
  (`MaxSavedSimilarNotes`) desde 0,60, con `RankSimilar` sobre la instantánea de `KntSemanticIndexCache` (sin el generador), solo entre notas
  de las personas y sin los pares con relación de una persona o descartados; peso = parecido con 3 decimales, orden = puesto. Las
  reindexadas desde su marca se repasan (`IKntSemanticIndexRepository.GetNotesIndexedSinceAsync`); otro índice borra todas. Ver
  `Notas.md` («Relaciones de KNote») y `Trabajos-en-segundo-plano.md`.
- Los textos del estado, el progreso y las preguntas son los de `Model/Core/SemanticIndexTexts`, comunes a las dos apps.

## Evaluación de la búsqueda (ProjectManager, solo en la Web)

La nota del sistema «Search test queries» (`@KNoteTestQueries`, tabla `SearchTestQueries`) en la carpeta «KNote Atlas»; una consulta por
petición (`EvaluateQueryAsync`: palabras y significado en cada índice, con y sin la instrucción) y el informe (`SearchEvaluationReport`,
con `Cutoffs`), guardado como nota `@KNoteSearchEvaluation`.

## Tests

Reglas en `Tests/NoteChunkBuilderTests`, `SemanticSearchRulesTests`…; servicio en `Tests/ServiceTests/Semantic*`, `SimilarNotesServiceTests`,
`SearchEvaluationServiceTests` con `Tests/Helpers/FakeEmbeddingGenerators` (1024 dimensiones: con menos, textos sin relación salían
parecidos); API en `Tests/InProcessIntegrationTests/Semantic*` y `SearchByMeaningInProcessTests`.

## En el `Server` (`SemanticSearchController`, `api/semantic`)

Todo actúa sobre el repositorio de la sesión. Sin proveedores de embeddings, los endpoints responden con un error claro. Modelos del
repositorio (`POST models` Admin), modelos de la instalación (`installation-models`, Admin), índice (crear, rehacer, cancelar, borrar el de
otro modelo: Admin, en segundo plano en `KntAtlasJobs`), búsqueda y parecidas (cualquier usuario, canceladas con la petición), evaluación
(ProjectManager y Admin, una consulta por petición). `NotesController.Search`/`Filter` no cambian; los informes de una lista por
significado repiten la búsqueda (`NotesListReportRequestDto.SearchMode`). Las opciones de palabras (`searchInDescription`,
`searchInNoteTasks`, `searchInResources`, apagadas sin ellas) van en `GET api/notes/search` y en los informes. Tests:
`InProcessIntegrationTests/SemanticIndexInProcessTests`, `SemanticSearchInProcessTests`, `SearchByMeaningInProcessTests` (generador falso
de `TestServices`).

## En la Web (`Pages/Atlas`, `IStore.SemanticSearch`, `api/semantic`)

- **Lo que depende del índice solo aparece si se puede usar**: `SemanticIndexTexts.CanSearch` sobre `GetIndexStatusAsync` (hay filas y el
  `Server` tiene su modelo). Los textos son los de `Model/Core/SemanticIndexTexts`, comunes con `ClientWin`.
- **La página KNote Atlas** (`Pages/Atlas/Atlas.razor`, rutas `atlas` y `atlas/evaluation`): una pestaña por parte, cada una para su rol.
  **Las que el usuario no puede usar se ven deshabilitadas y su contenido no se dibuja** (no piden nada al `Server`); solo se dibuja la
  elegida, así que cada una lee su estado al abrirse. La elegida va en la URL (`?tab=models|personalization|index|resources|noise|summary|
  evaluation`) y en `localStorage` (`knt-atlas-tab`); texto e icono de `KntSections`. Una parte nueva es otra pestaña.
  `AtlasSemanticIndex` sigue el progreso con `KntJobWatch`.
- **Búsqueda** (`NotesSearch.razor`): modo «Words / Meaning» (`RadzenRadioButtonList` bajo la caja; la caja sin etiqueta flotante, que la bajaba
  respecto al botón y quitaba el placeholder, con una ayuda de la sintaxis en un tooltip anclado a ella, textos `SearchHelp_*` de `KntTexts`) en la URL (`mode=meaning`) y en la clave de la posición de la lista. En
  «Words», «Search in note description / tasks / resources» **desmarcadas por defecto** (decisión del propietario, aunque en `ClientWin` la de
  la descripción venga marcada), en la URL (`inDescription`, `inTasks`, `inResources`) y en la clave de la lista (`OptionsKeyMark`). En
  «Meaning», «All / Photos / Documents» (`kind`, `KindKeyMark`): con fotos o documentos, `ResourceSearchResults` sustituye a `NotesGrid`
  (miniaturas pedidas una a una a `api/resources/{id}/thumbnail`; doble clic, `NoteResourceViewer` con `Page`).
- **La búsqueda no espera al índice**: con `IndexBeingUpdated` el aviso (`SemanticPendingNotice`) lo dice y, cuando `JobsHubClient.JobReceived`
  trae el fin del `IndexRefreshJob` con notas puestas al día, ofrece «Search again» **sin cambiar la lista sola**; con `IndexMaintainedBy` no
  se pide nada. Igual en las parecidas (`NoteSuggestedRelations`).
- **Por significado no hay paginación en el `Server`**: `KntMeaningSearchPages` busca con la primera página que pide `NotesGrid` y da las
  demás en memoria (`NoteListSorter`). `NotesGrid.ShowSimilarity` añade «Similarity» y «Fragment» (sin orden por cabecera). Filtro: «Talks
  about…» (`NotesFilterDto.MeaningText`). Imprimir y exportar repiten la búsqueda en el `Server`.
- **Notas parecidas**: dentro del grupo «Suggested by KNote» (`Pages/Notes/NoteSuggestedRelations`, ver `Notas.md`, «Relaciones de KNote»).
- **Search evaluation** (`Pages/Atlas/SearchEvaluation`, ProjectManager+): una petición por consulta con progreso y «Cancel» (deja el informe
  de las hechas); el informe con `ViewMarkdown`.

## En ClientWin

- **Proveedores** (`AiProviderEditorCtrl`, *Tools* › *Manage AI providers*): «Kind» (`AiProviderRef.Kind`), «Context size» (solo el chat de
  Ollama), «Test» (`AiProviderTester`). Las listas de modelos de chat solo usan los de tipo `Chat`. El generador de embeddings es
  `Store.EmbeddingGenerators` (`AiEmbeddingGenerators` sobre `Settings.Ai.Providers`, leídos cada vez), puesto en cada servicio por
  `Store.AddServiceRef`.
- **Ventana KNote Atlas** (`AtlasCtrl`, `[KntAuthorize(Guest)]`, no modal, `AtlasForm`): secciones en una lista (`EnumAtlasSection`). Las
  del Admin son `Ctrl` incluidos e incrustados (`RepositoryAiModelsCtrl`, `RepositorySemanticIndexCtrl`, `RepositoryResourcesCtrl`), que
  solo se cargan para quien puede usarlas (`IsAvailable`, el rol de su comando; si no, en gris con `WhoCanUse`). Los cambios sin guardar
  se preguntan antes de cambiar de repositorio o cerrar. Guardar los modelos relee el estado del índice. Empieza en el repositorio activo;
  `LoadAsync` descarta la respuesta si entretanto se eligió otro.
- **Indexado** (`Core/SemanticIndexJob`, `Store.SemanticIndex`): del `Store`, no del editor (el editor se puede cerrar), como trabajo de la
  mesa `Ai`, con el `ServiceRef` del repositorio (usuario y rol de la app). Publica su progreso en `Store.Events`
  (`SemanticIndexProgressChanged`, en el hilo de la UI, unas pocas veces por segundo). Al cerrar la app se cancela (lo hecho queda).
- **Búsqueda** (`NotesSearchParamCtrl`): placeholder por modo y enlace «How to search» (un `ToolStripDropDown`, que se cierra al pulsar
  fuera), con los textos `SearchHelp_*` de `KntTexts`, los mismos que la Web. «Words / Meaning» solo si el repositorio puede (`Store.CanSearchByMeaningAsync`: índice con filas y
  su modelo en esta instalación). `NotesSelectorCtrl` carga con `SemanticSearch.SearchAsync` (`ByMeaning`, `PendingNotes`,
  `UpdateIndexAsync`); «Similarity» y «Fragment» son columnas no enlazadas (`CellFormatting`). Imprimir y exportar no llevan el fragmento y
  se niegan con una lista de recursos. Fotos y documentos: `ResourceSearchHitDto` como filas (`ByResources`, `ResourceHits`,
  `GetThumbnailAsync`, `ResourceToOpen`); «Gallery» abre `Views/ResourceGalleryForm` (no modal, sincronizada con la lista).
- **«Update index»** del aviso (Admin, `NotesSelectorCtrl.RunFullIndex`): al terminar repite la búsqueda si la lista es la misma
  (`_searchAfterIndex`, que anula cualquier carga nueva). El aviso solo sale si una indexación completa puede poner al día algo
  (`NotesForFullRun`/`NotesWithoutFiles`). **La búsqueda no espera al índice**: `IndexBeingUpdated`; con el fin del `IndexRefreshJob`
  (`ApplyJobChanged`), «Search again» sin cambiar la lista sola. Con el mantenimiento activo, `IndexMaintainedBy`.
- **Volver a la pestaña *Search/Filter*** (`GoActiveFilter`) repite la última búsqueda con `bringIndexUpToDate: false`: con Ollama sin GPU,
  cada vuelta esperaba a la puesta al día. Búsqueda y filtro largos con `WorkProgressForm` (ver `ClientWin-UI.md`).
- **Notas parecidas**: dentro del grupo «Suggested by KNote», tercera lista de la pestaña «Trace notes» de `NoteEditorForm` (creada en
  código, envuelve el `SplitContainer` del Designer), oculta si no hay nada que sugerir o con la nota nueva.
  `NoteEditorCtrl.GetSuggestedRelationsAsync` quita también las relaciones añadidas sin guardar. «Confirm ...» y «Dismiss», no en consulta.
- No hay evaluación de la búsqueda (solo la Web).
- Tests: `RepositoryAiModelsCtrlTests`, `RepositorySemanticIndexCtrlTests`, `NotesSelectorCtrlMeaningTests`,
  `NoteEditorCtrlSuggestedRelationsTests`, `AiEmbeddingGeneratorsTests`, `AtlasCtrlTests`.
