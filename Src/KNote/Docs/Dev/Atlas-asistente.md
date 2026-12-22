# KNote Atlas: el asistente de IA

Especificación: `C:\Dev\KNote-Atlas\03-Etapa-1.md`. Lo común de la IA de las dos apps está en `KNote.Ai` (carpeta `Ai/`).

## `KNote.Ai`

- `AiChatClientFactory.Create(AiProviderRef, tools)`: el `IChatClient` de `Microsoft.Extensions.AI` para OpenAI (**Responses API**:
  sin `reasoning_effort`, con `store=false`), Anthropic u Ollama. `AiProviderRef.Kind` (`Chat`/`Embeddings`; los ficheros antiguos
  cargan como `Chat`): las listas de modelos de chat solo ven los `Chat`. `ContextWindow` es el `num_ctx` del chat de Ollama.
  `ResolveApiKey`: la clave configurada o la variable `OPENAI_API_KEY`/`ANTHROPIC_API_KEY`. Anthropic con
  `AnthropicMaxOutputTokens` (64000): sin él, el `IChatClient` del SDK envía `max_tokens` 1024 y corta las respuestas.
- `AiChatTurnStreamer`: el turno con streaming y herramientas, el mismo en la Web y en `ClientWin`; el turno solo se añade a la
  conversación cuando la respuesta termina (un fallo no deja mensajes huérfanos).
- `KNoteAiTools`: las herramientas sobre la capa `Service` (`search_notes`, `get_note_details`, `create_task` y las de abajo). Lo que
  cada app hace distinto (dónde guarda, cómo muestra una nota) lo aporta un `IKNoteAiToolsHost` (`ClientWin`: `Core/KNoteAiToolsHost`;
  `Server`: `Ai/ServerAiToolsHost`).
- `AiProviderTester.TestAsync`: el botón «Test» de los proveedores de las dos apps.

## Sesiones (`IKntService.AiSessions`, `KntAiSessionCommands.cs`, Staff)

- Cada conversación es una nota `@ChatSessions` en la carpeta `AI Assistant sessions`, con el proveedor y el modelo en los atributos
  `AiProvider`/`AiModel` y una `NoteTask` del usuario que la vincula a él (`NotesFilterDto.TaskUserId`). Tipo, atributos y carpeta se
  crean la primera vez con `KntSystemNotes` dentro de `KntAuthorizationBypass` (ver `Service/CLAUDE.md`). **Solo el usuario de la sesión
  puede leerla o guardarla.**
- La conversación va en `Description` con `Model/Dto/AiChatSessionTranscript`: Markdown legible con un comentario HTML oculto por mensaje
  (el del asistente lleva el uso en JSON), del que se recuperan los turnos exactamente. **Formato común** de las dos apps, que se retoman
  las sesiones la una a la otra (con su proveedor y modelo si siguen configurados: `AiProviderSelection.ForSession`).
- **Filtro de la lista** (el mismo que el de los hilos del chat room, en las dos apps): las reglas y los textos en
  `Model/Core/ConversationFilterRules`, y lo que tiene el usuario ahora en `Model/Core/ConversationFilter` (el título, en memoria mientras
  escribe; los mensajes, 500 ms después y solo vale la última respuesta). `AiSessions.FindAsync` busca en los mensajes con
  `Service/Core/KntConversationSearch`: el repositorio da las notas candidatas con su filtro de siempre (solo letras y dígitos, sin
  comodines) y **decide lo que se lee de la conversación** (`TextsOf`), no las marcas ocultas. El `Ctrl` o la página tiene el
  `ConversationFilter` y la lista filtrada; `Views/ConversationFilterPanel` y `Shared/KntConversationFilter` son la caja. Se borra cuando
  aparece en la lista una sesión recién guardada. En `ClientWin` la búsqueda va en otro hilo (Sqlite es síncrono y pararía la ventana).

## Contexto (`IKntService.AtlasContext`, `KntAtlasContextCommands.cs`)

- Tres notas del sistema en «KNote Atlas» (`Service/Core/KntAtlasNotes`): el perfil (`@KNoteProfile`), el glosario (`@KNoteGlossary`,
  tabla `Term | Meaning | Also written as`), uno de cada (con varios, el más antiguo), y las instrucciones de cada tarea
  (`@KNoteTaskPrompt`: `Task`, `Mode` = `Add`/`Replace`, `Active`; una activa por tarea). Las ventanas (Guest) no crean nada; crear es de
  ProjectManager.
- `Model/Core/AiPromptComposer` monta lo que recibe la IA por capas: reglas fijas de `AiTaskCatalog` (usuario, rol, repositorio, fecha) →
  instrucciones de la tarea → perfil recortado a 2.000 palabras → términos del glosario de la conversación; sin comentarios HTML ni
  apartados vacíos (`AtlasMarkdown.Clean`). **Los términos (`GlossaryTable.Find`) se ordenan por su primera aparición: uno nuevo solo se
  añade al final**, para no romper la caché del proveedor. `ComposeAsync` es Staff; `KNote.Ai/AiAssistantContext` lo usa en las dos apps
  y, si falla, monta solo las reglas y las instrucciones de serie.
- **Términos propuestos para el glosario** (etapa 5, 5.6): los propone la IA al escribir una ficha, o una persona, y esperan fuera del
  glosario. Ver «El glosario que crece» en `Atlas-conocimiento.md`.
- **Notas protegidas** (perfil, glosario, instrucciones, consultas de prueba, relevancia): solo PM y Admin, también con la autorización
  apagada (ver `Service/CLAUDE.md`).

## Herramientas de consulta (`Ai/KNoteAiQueryTools.cs`)

- `find_notes_about`, `filter_notes`, `get_folder_tree`, `get_note_items`, `get_tasks`, `lookup_glossary`, `check_repository_hygiene`, además
  de `search_notes` y `get_note_details`. **La lista se calcula en cada turno** (`GetToolsAsync`: `find_notes_about` solo con índice utilizable,
  `lookup_glossary` solo con términos).
- El modelo escribe nombres: `AiFolders` y los `Find*` los traducen (sin mayúsculas ni acentos) y, si faltan o hay varios, devuelven las
  opciones.
- **Las notas del sistema quedan fuera de todas**; `filter_notes` lo hace en la consulta (`ExcludeNoteTypeIds`) para que paginación y
  total sean correctos. `get_note_details` corta en `MaxNoteTextLength` con aviso y añade los términos del glosario; `get_tasks` usa una
  ventana exacta; `get_note_items` no da el texto de las alarmas *Execute KntScript*.
- Lectura de documentos (`Ai/KNoteAiDocumentTools.cs`, `Model/Core/AiDocumentToolRules`, solo lectura): `read_document` (el texto guardado o
  leído al vuelo **sin guardarlo**, por páginas, cortado a 40.000 caracteres, `fromPage`/`toPage`) y `view_document_pages` (páginas de un PDF
  como imágenes del turno, solo con un modelo que ve imágenes).

### La base de conocimiento primero (6.1, L1–L5; `Ai/KNoteAiKnowledge.cs`, `Model/Core/AssistantKnowledgeRules`)

- `find_notes_about` y `search_notes` ponen **delante, en su bloque, hasta 3 fichas** de las que encontró la propia búsqueda, aunque
  quedaran detrás de las 20 notas que se muestran (`WithCardsFirstAsync`). Solo las escritas y activas; una archivada va entre las notas,
  marcada; una vacía no sale. En una búsqueda por palabras va delante solo la ficha que las lleva en el nombre (`Names`): una que las
  menciona es una nota más.
- **Lo que escribe KNote lleva `Kind`** («Knowledge card», «Extraction», «Summary», «Translation»), también en `filter_notes`.
  `NoteMinimalDto` no dice el tipo: se pide una lista por cada tipo de KNote que exista (`GetKNoteKindsAsync`).
- `get_note_details` da las fichas y las extracciones **sin la cabecera ni las marcas ocultas** (`TextToRead`; eran la mitad de una ficha) y,
  delante de una ficha, una línea (`CardNotice`): cuándo se escribió, de cuántas notas, las cambiadas y borradas desde entonces
  (`Knowledge.GetCardSourcesAsync`, por la fecha de las notas, así que una etiqueta cuenta). Qué notas leer y cómo citar va **detrás del texto**
  (`CardGuidance`): delante de algo tan largo, qwen3.5:9b lo olvidaba.
- De cualquier nota, el JSON lleva las letras con acento tal cual (`RowOptions`): escapadas gastaban seis caracteres cada una.
- **Las indicaciones van en el resultado de las herramientas, no en las reglas fijas**: los modelos pequeños las siguen mejor ahí y sin
  fichas no cuestan nada. Si algo de las fichas falla, queda un aviso en el registro y la búsqueda responde como sin ellas.

### La higiene del repositorio (6.3, L10–L12; `Notes.GetHygieneReportAsync`, `Service/Core/KntHygiene`, `Model/Core/HygieneRules`)

- `check_repository_hygiene` (Staff) calcula la lista cada vez, **sin IA y sin guardar nada**: posibles duplicados, notas cortas olvidadas,
  carpetas casi vacías y archivos perdidos, 20 de cada clase y cuántas hay. El modelo solo la presenta.
- **Duplicados**: las `@Similar` que guarda «Suggested relations», desde `PossibleDuplicateSimilarity`, con 200 caracteres o más las dos (dos
  portadas de revista se parecen mucho). `GetLinkedPairsAsync` da también las relaciones de las personas con peso 1: se restan con una
  segunda lectura (`HygieneRules.Duplicates`). Descartar o relacionar la pareja la quita, así que no hace falta una lista de descartadas.
  Sin el trabajo, o sin su primera pasada, el resultado dice que pueden faltar.
- **Notas cortas**: `GetForgottenNoteIdsAsync` (los dos ORM) deja en la base de datos las de texto guardado largo: leerlas todas eran 18
  millones de caracteres en un repositorio de 800 notas. Después se mide el texto como se lee, sin HTML.
- **Carpetas**: nunca las del sistema ni lo que hay dentro, las de KNote ni la de inicio; la única nota de una carpeta no se da si es del
  sistema.
- **Archivos perdidos**: los recursos que no están en la base de datos (`ContentInDB`) y cuyo fichero no está en la carpeta de recursos de **este**
  proceso (la Web y `ClientWin` pueden tener otra). De cualquier nota menos las del sistema. Se lista cada carpeta una vez, sin `File.Exists`: uno a
  uno es lento en red, y sin permisos responde que no existe. Si la carpeta no se puede leer, `FilesChecked` es `false` y no se da
  ninguno; si faltan todos, se avisa de que la carpeta configurada puede no ser la correcta.
- **Informe «Repository hygiene»** (`Reports/HygieneReport`, Staff; «Tools» de `ClientWin` y «Utils» de la Web, `GET api/reports/hygiene`): lo
  mismo sin IA y con las listas completas (`GetHygieneReportAsync(int.MaxValue)`), en la previsualización de informes de cada aplicación. El número de
  una nota es un enlace: `knt-note:N` en `ClientWin` (`ReportPreviewForm.OpenLink`, `NoteCitations`) y `notes/number/N` en la Web.

## Acciones (`Ai/KNoteAiActionTools.cs`, `Model/Core/AiActionRules`, `Service/Core/KntAiActionExecutor`)

- `create_note` se hace al momento; las demás (`append_to_note`, `replace_note_text`, `move_note`, `set_tags`, `add_task`, `add_alarm`,
  `add_email_alarm`, `set_attribute`, `relate_notes`, `create_folder`, `process_document`, `extract_knowledge`, `propose_card`) **solo se proponen**: la herramienta añade un
  `AiActionDto` a `TurnActions` y le dice al modelo que está pendiente. La app muestra la tarjeta y lo aceptado lo ejecuta
  `KNoteAiTools.ExecuteActionsAsync`, **no el modelo**, con los comandos de siempre y los roles del usuario. **El ejecutor vuelve a mirar
  la nota: no se fía de lo que llega.**
- Un tipo aprobado para la conversación (`AutoApprovedActionKinds`) y un cambio en una nota creada en ella se hacen al momento; `BeginTurn`
  lo recibe en cada turno (el `Server` no guarda nada entre peticiones). La casilla de la tarjeta solo aprueba los tipos aceptados en ella.
  Nivel C (`create_folder`, `add_email_alarm`, `replace_note_text`): tarjeta también en una nota nueva (`NeedsCard`).
- **El historial que recibe el modelo lleva cada acción como llamada + resultado** (`BuildMessages`): con solo el texto, los modelos
  pequeños aprendían a escribir lo propuesto en vez de llamar a la herramienta. Lo de «no preguntes lo que ya pregunta la tarjeta» y «nada
  espera» va **en el resultado de la herramienta, no en las reglas fijas**. El historial lleva los argumentos (p. ej. las etiquetas de
  `set_tags`).
- **Una acción repetida no se hace** (`AiActionRules.IsRepeated`).
- `replace_note_text` es lo único que quita texto (el anterior queda en el historial, y la tarjeta lo dice): el texto nuevo va solo en la tarjeta (`CardText`) con un sello del texto
  (`TextStamp`): si la nota cambió mientras esperaba, no se sustituye. **En una ficha o una extracción se rechaza** (`ReplaceError`, en la
  herramienta y en el ejecutor): perdería su cabecera y sus marcas. `append_to_note` sí se permite.
- Las alarmas son del usuario que las ejecuta y su tipo lo fija la herramienta: **nunca un script**. Tras una tarea o una alarma el
  ejecutor guarda la nota (su estado se calcula al guardar).
- `MinRoleOf`: `create_folder` pide ProjectManager, pero se ofrece desde Staff para que el modelo explique por qué no.
- `open_note_editor` no es una acción (`IKNoteAiToolsHost.OpenNoteEditor`); `create_note` no abre el editor; `create_task` sí.
- Se guarda en el comentario oculto sin los datos para ejecutarla; lo propuesto sin responder se lee como `NotConfirmed`.
- **Una acción nueva necesita su caso en el ejecutor, su `KindName` y entrar en `Kinds`.**
- **`process_document`** (`Ai/KNoteAiProcessDocumentTool.cs`, `Model/Core/AiDocumentProcessRules`): resumen extendido o traducción de un
  documento de una nota. **Siempre con tarjeta**, también con su tipo aprobado, y sin «Don't ask again» (`CanBeApproved`,
  `CanDontAskAgain`, `ApprovedKinds`): tarda y puede costar. La tarjeta lleva la estimación con el modelo del host
  (`GetDocumentModelAsync`); no pasa por el ejecutor: aceptada, `IKNoteAiToolsHost.StartDocumentProcessAsync` la lanza en segundo plano
  y al modelo se le dice que solo empezó. Solo se ofrece si el host puede (`CanProcessDocuments`).
- **`extract_knowledge`** (6.2, L6–L8; `Ai/KNoteAiKnowledgeActionTools.cs`, `Model/Core/AiKnowledgeActionRules`): una extracción de
  conocimiento, con el mismo host, modelo, tarjeta y arranque que `process_document` (`AiActionRules.StartsRun`, `StartRunAsync`). Para la
  tarjeta hace la llamada de los conceptos (`AiKnowledgeExtractor.EstimateAsync` con `IKNoteAiToolsHost.CreateChatClient`), que van en
  `AiActionDto.Extraction` y no se piden otra vez. Los errores y lo repetido se miran **antes** de esa llamada; sin notas no se propone nada.
  La tarjeta lista las 10 primeras notas que lee (`AiKnowledgeActionRules.NotesLine`): las que solo nombran el asunto se ven antes de aceptar.
- **`propose_card`** (6.2, L9): una candidata de la base de conocimiento (`Knowledge.ProposeCardAsync` con `NoteIds`, 20 como mucho), origen
  `EnumKnowledgeCandidateSource.Assistant`. Solo a petición del usuario; las notas que escribe KNote no cuentan. Su descripción dice que se
  llame enseguida y que una ficha de un asunto más amplio no es la misma: sin eso, `qwen3.5:9b` se quedaba dando opciones.

## Respuestas vacías (`Ai/AiEmptyAnswer`)

Los modelos pequeños a veces piensan lo siguiente que harán y acaban ahí, sin texto ni llamada. `AiChatTurnStreamer` lee al modelo a través de
`AiEmptyAnswer.StreamAsync`: si el turno acaba vacío le pide **una vez** que siga, con las llamadas ya hechas y sus resultados (nada se lee dos
veces); si vuelve a quedar vacío, la respuesta lo dice (`NoAnswer`). Nunca después de una acción (se haría o se propondría dos veces) ni si la
respuesta se cortó. Los tokens de las dos llamadas se suman y lo añadido no queda en la conversación.

## Imágenes y archivos (`AddAttachmentAsync`/`GetAttachmentAsync`, `Model/Core/AiAttachmentRules`)

- Al enviar, cada archivo se guarda como recurso de la nota de la sesión; `AiChatRequestDto` solo lleva su referencia. `AiTurnAttachments`
  lee las imágenes, las reduce (`AiImageReducer`, lado mayor 1.600 px, EXIF aplicado) y van como `DataContent` **solo en ese turno**; del
  historial el modelo solo recibe los nombres.
- **Las imágenes no se muestran por la URL del recurso** (se sirve sin sesión y su fichero puede estar en otra instalación): cada app pide
  una vista reducida que comprueba al dueño (`GetAttachmentAsync`) y la dibuja como `data:`.
- `AiModelCapabilities`: Ollama lo dice en `/api/show`; OpenAI y Anthropic se dan por buenos. SkiaSharp va en `KNote.Ai` (trampa de la
  publicación en el `CLAUDE.md` raíz).
- `attach_file` copia un adjunto a una nota (solo se ofrece con adjuntos). `view_note_images`: 3 imágenes por llamada y 9 por turno
  (`AiToolImages`), no en el resultado de la herramienta (cada proveedor lo trata a su manera) sino en un mensaje detrás que añade
  `AiToolImagesChatClient`.

## Razonamiento y búsqueda en Internet

- `AiChatTurnStreamer` separa `TextReasoningContent` en eventos `reasoning` con texto, tiempo y tokens. `AiChatTurnDto.Reasoning` va con
  `[JsonIgnore]`: no se guarda ni viaja; solo `ReasoningTokens` queda en el comentario oculto. **No se pide nada a ningún proveedor**:
  OpenAI responde 400 a `reasoning.summary` con los modelos que no razonan.
- Internet (`Ai/AiWebSearch.cs`, `Model/Core/AiWebSearchRules`): solo en un turno con «Search the Internet» encendido (empieza apagado en
  cada conversación, no se guarda) y un proveedor que puede (`SupportsWebSearch`: OpenAI, Anthropic, u Ollama con `WebSearchApiKey`, un
  secreto). OpenAI/Anthropic reciben `HostedWebSearchTool`; Ollama `web_search`/`web_fetch` (`OllamaWebSearch`, nunca lanza). El mensaje de
  sistema lleva siempre `SystemRules`, `SystemRulesOff` o `SystemRulesUnavailable` (**sin ellas el modelo respondía de memoria como si
  hubiera buscado**). Las citas que no están en el texto se añaden como «Sources:».

## La guía del asistente (`Ai/AiAssistantGuide`, `AiAssistantGuideDto`)

- Lo que el asistente puede hacer por la persona, en grupos con ejemplos (buscar y leer, escribir y organizar, tareas, documentos, base
  de conocimiento, higiene, Internet), lo que pide confirmar y lo que no hace. La bienvenida de una conversación vacía y la ayuda de las
  dos apps, en el idioma de la interfaz (`AiTexts`).
- **Sale de las herramientas del momento**: `KNoteAiTools.GetGuideAsync(supportsWebSearch)` toma los nombres de `GetToolsAsync` (así que
  `ModelSeesImages` va antes) y el rol; un grupo sin ninguna de sus herramientas no está disponible, y lo que falta dice por qué (índice
  semántico sin preparar, modelo que no ve imágenes, rol, proveedor sin búsqueda en Internet). Un glosario sin términos o una conversación
  sin archivos no son un límite.
- **Una herramienta nueva va en un grupo** (`AiAssistantGuide.Catalog`): `AiAssistantGuideToolsTests` falla si una de `GetTools()` no
  está en la guía o si la guía nombra una que no existe.
- **Cada ejemplo va con su herramienta** (`Example(Tool, Text)`): sin ella no se ofrece (en un grupo que sigue disponible por otras), para
  no proponer lo que el asistente no puede hacer ahora.
- `Markdown` es la guía entera, para la ventana de ayuda (sin título: lo pone la ventana); `About` (qué es el asistente: un chat de uso general con los modelos de IA configurados que además trabaja con KNote; abre la bienvenida y la guía), `Intro`, `Groups` (con `Id` para el icono de la
  Web) y `Footer`, la bienvenida, que **solo muestra los grupos disponibles con ejemplos**: lo que falta y por qué está en la guía entera.
- **No va en las instrucciones del modelo**: costaría tokens en cada turno y los modelos pequeños exageran lo que pueden hacer; a «¿qué
  puedes hacer?» responde con sus herramientas, y la guía es la respuesta fiable.

## Tests

`Tests/AiAssistantGuideTests`, `Tests/AiActionRulesTests`, `AiAttachmentRulesTests`, `AiImageReducerTests`, `AiDocumentToolRulesTests`, `AiWebSearchTests`,
`AtlasContextRulesTests`, `AssistantKnowledgeRulesTests`, `AiKnowledgeActionRulesTests`;
servicio en `Tests/ServiceTests/Ai*Tests`, `AssistantKnowledgeToolsTests` y
`AtlasContextServiceTests` (herramientas llamadas por nombre, como el modelo) y `AiAssistantGuideToolsTests`; API en `InProcessIntegrationTests/AiActionsInProcessTests`, `AtlasInProcessTests`, `WebSearchInProcessTests`, `AiAssistantInProcessTests`. En `ClientWin.Tests`, los
de la vista (`AiChatHtmlTests`, también la bienvenida y la guía) y el `Ctrl`. Con modelos reales: `Pruebas-IA-y-medidas.md`.

## En el `Server` (`AiAssistantController`, `AtlasController`)

- Staff+ (como el asistente de `ClientWin` y los comandos de sesiones). `POST chat` con las herramientas de
  `KNoteAiTools.GetToolsAsync` para cada petición; `Ai/ServerAiToolsHost` guarda las notas de `create_task` y `create_note` en Home y las
  anuncia con eventos `noteCreated`. `chat` y `POST actions` activan `EnforceAuthorization`. Cancelar la petición (`RequestAborted`) corta
  la llamada al proveedor. El mensaje de sistema lo monta `AiAssistantContext` con el servicio de la petición.
- Adjuntos: `POST sessions/attachments` (antes de enviar; `POST chat` lleva `SessionNoteId` y `Attachments`) y
  `GET sessions/{noteId}/attachments/{resourceId}/preview` (comprueba al dueño). `GET providers/{alias}/capabilities` dice si ve imágenes.
  `webSearchApiKey` igual que `apiKey`; `AiProviderInfoDto.SupportsWebSearch` dice si busca, sin la clave.
- `GET guide?provider=` (la guía del asistente para ese proveedor o el predeterminado), con `EnforceAuthorization` como un turno.
- `process_document` y `extract_knowledge` desde el asistente: `ServerAiToolsHost` (con `KntAtlasJobs`, `AiProvidersCatalog`, `KntRepositories` y el usuario de la
  petición) encola el trabajo en el repositorio de la sesión con el modelo sin alias (el LLM recomendado o el predeterminado).
- `AtlasController` (`api/atlas`): leer, cualquier usuario; crear las notas, ProjectManager y Admin; `compose`, Staff+. Las notas se guardan
  con la API de notas de siempre: **la regla de guardado está en el `Service`**, así que un Staff recibe un 400 con su motivo aunque
  `api/notes` acepte Staff.
- Tests: `InProcessIntegrationTests/AiAssistantInProcessTests` (`ScriptedAiChatClientProvider`), `AtlasInProcessTests`, `AiActionsInProcessTests`.

## En la Web (`Pages/AIAssistant`, `IStore.AiAssistant`; `Pages/Atlas`, `IStore.Atlas`)

- `AIAssistant` es el caso de uso; `AiChatView`/`AiSessionsList`, la presentación. Splitter vertical con el panel del chat en
  `Size="calc(100% - 90px)"` (ver `Web-UI.md`). Los tokens solo de la sesión abierta (`GetFilterMinimalAsync` no lee la descripción).
- **Streaming**: `ChatAsync` lee los server-sent events con `SetBrowserResponseStreamingEnabled(true)` + `ResponseHeadersRead` y da un
  `IAsyncEnumerable<AiChatStreamEventDto>`; un error, antes o durante, acaba en un evento `error` ya notificado. **El servidor no guarda la
  conversación**: la página manda los turnos anteriores en cada pregunta y repinta como mucho cada 100 ms.
- **Guardado**: `SaveSessionAsync` tras cada respuesta y otra vez antes de dejarla si aquel falló (compartido, ver `Web-UI.md`). Cambiar de
  proveedor empieza otra conversación; al retomar una sesión, su proveedor y modelo (`AiProviderSelection.ForSession`) o el predefinido.
- **En su ventana** (`AIAssistantWindow`, `aiassistant/window?sessionId=`, `OpenSession`): el botón que la abre está desactivado mientras
  responde o queda un guardado pendiente, para pasar la sesión guardada. Cerrarla mientras responde o sin guardar pregunta
  (`WatchUnsavedChangesAsync`, `HasUnsavedChanges`).
- **Acciones**: `AiActionsCard` en el último turno; `AIAssistant.OnActionsAnswered` rechaza lo no aceptado, ejecuta lo demás
  (`RunActionsAsync`), guarda y, si se aceptó algo, envía el turno de continuación (`SendTurnAsync` con `automatic`, sin mostrar la pregunta).
  Enviar con la tarjeta abierta la rechaza. Notas cambiadas: `NotifyNoteSavedAsync`. «Don't ask again» solo si `AiActionRules.CanDontAskAgain`.
  `openNote` abre el editor y deja un enlace: como no lo abre un clic, el navegador puede bloquearlo.
- **Archivos**: `js/aiAttachments.js` (pegar, soltar, elegir) → `AIAssistant.OnAttachment`; quedan en `pendingFiles` hasta que el turno se
  responde y `SaveFilesAsync` los sube antes de enviar (`Saved`: no se suben otra vez si falla el modelo). `AiAttachmentsView` pide las
  imágenes por `GetAttachmentPreviewAsync` y las dibuja como `data:` (**la URL de un recurso se sirve sin sesión**). Las vistas previas son de
  `AiChatView` (`Previews`), porque el mensaje cambia de componente al responderse.
- **Internet**: `AIAssistant.webSearch` (solo con `SupportsWebSearch`), apagado en `StartSession`; aviso `AiWebSearchRules.Notice`.
  **Razonamiento**: acumulado con los eventos `reasoning` y puesto en el turno al terminar; `AiChatView` lo muestra plegado en un `<details>`.
- **Guía**: `AIAssistant.LoadGuideAsync` (`GetGuideAsync`, sin avisos, con `KntLatestRequest`) al abrir, al cambiar de proveedor, de sesión
  o empezar otra. `AiChatView` pinta la bienvenida sin turnos (iconos de `AiGuideIcons`); un ejemplo va a la caja (`ExampleChosen`, con
  foco) y el enlace o el botón de ayuda de la cabecera abren `AiAssistantGuideDialog` (`ViewMarkdown` con `DisableHtml`). Sin
  proveedores (`NoProviders`, solo si la lista se leyó bien) la conversación lo dice en lugar de los ejemplos, con el enlace a la guía.
- **Contexto** (pestaña *AI personalization*, `Pages/Atlas/AtlasPersonalization`): una sección por parte que lee lo suyo (`KntLatestRequest`,
  Retry con `AtlasLoadError`); «What the AI receives» (`AtlasPromptSection`, Staff+, `AiPromptComposer.Summary`). La nota se edita en su
  ventana (`KntWindows.OpenEditAsync`), abierta justo tras la respuesta al crearla; tras crear o rellenar, `Changed` recalcula y con
  `KntWindows.NoteSaved` se releen todas. Crear y personalizar con `AuthorizeView` (ProjectManager, Admin).

## En ClientWin (`KNoteAIAssistantCtrl`, `KNoteAIAssistantForm`)

- **Qué es de `KNote.Ai` y qué de `ClientWin`**: `KNoteAIAssistantCtrl.ApplyProvider` combina
  `AiChatClientFactory.Create(providerRef, new KNoteAiTools(ServiceRef.Service, new KNoteAiToolsHost(Store, ServiceRef)).GetTools())`; cada
  turno envía las herramientas de ese momento (`GetToolsAsync`). Cada turno es `AiChatTurnStreamer`, el de la Web: el turno solo se añade a
  la conversación cuando la respuesta termina (un fallo no deja mensajes huérfanos).
- **Contexto**: antes de cada turno, `AiAssistantContext` con el `ServiceRef` de la conversación (`LastSystemPrompt`). `RootSystemChat` es
  solo la capa de instrucciones: con su valor de serie (`KntConst.DefaultRootSystemChat`) van las de KNote; el `System` de un `@Prompt` o el
  que fija un script (también el motor «ln») sustituyen solo esas; reglas fijas, perfil y glosario se mantienen.
- **`Core/KNoteAiToolsHost`**: destino de las notas (la carpeta por defecto si es del repositorio del asistente; si no, su Home); guarda
  **solo por el `Service`** y abre la nota con `NoteEditorCtrl.LoadModelById(service, noteId, false)` + `Run()`, **con `false`**: `Run()` ya
  refresca, y dos refrescos a la vez (`ModelToControls` es `async void`) duplicaban las relaciones. **Captura el `SynchronizationContext` en
  su constructor** (siempre en el hilo de UI, desde `ApplyProvider`) y hace `_uiContext.Post(...)`: la pipeline del SDK de IA puede
  perderlo. Es la única dependencia de `Core` hacia `Controllers`. `CanChangeNote` no deja cambiar una nota abierta en un editor
  (`Store.IsNoteBeingEdited`); `OnNoteChanged` publica `EntitySaved<NoteExtendedDto>`. `process_document`: da el modelo
  (`Store.GetPhotoDescriberAsync`) y lanza `Store.DocumentProcessing` en el hilo de la UI (tests `KNoteAiToolsHostDocumentTests`).
- **Acciones**: la tarjeta es HTML de `AiChatHtml` y responde con `postMessage('knt-actions:...')` → `AiChatWebRenderer.ActionsAnswered` →
  `AnswerActionsAsync`. En la vista Markdown, un cuadro de diálogo (todo o nada) con `AiActionRules.PlainCardText`.
- **Parar**: `StopAnswer` (Send pasa a Stop) cancela el turno, que acaba en `OperationCanceledException` (también envuelta por el SDK) y no
  añade nada; la pregunta y sus archivos siguen en la caja. Ctrl+Enter nunca para. **Cerrar la ventana no para la respuesta**: termina y se
  guarda (el propietario lo probó y lo deshizo).
- **Repositorio** (`ServiceRef`): donde buscan las herramientas, guarda `create_task` y están las sesiones; el combo «Sessions in the
  repository» (los enlazados con Staff); cambiarlo empieza otra conversación (`SetRepository` tras `LeaveSessionAsync`). Desde el menú
  empieza en `AppUserState.Session.LastAiRepositoryId`; un script, en el de la carpeta activa. `ApplyRepository` es `internal` (los tests;
  `SetRepository` guarda la configuración real).
- **Sesiones** (solo con `PersistSession`, que pone `KNoteManagementCtrl` al abrir desde el menú; los scripts no crean sesiones salvo que la
  activen): guardar tras cada respuesta; si falla, `SessionPendingSave` y reintento antes de dejar la conversación o al cerrar.
  `OpenSessionAsync` con `AiProviderSelection.ForSession` o `GetPreferredProvider`. La vista Markdown muestra la conversación como se guarda
  (`AiChatSessionTranscript.Write`).
- **Archivos** (`PendingAttachments`, solo con `PersistSession`): Attach, Ctrl+V (`Utils/KntClipboardFiles`) o soltar;
  `SaveAttachmentsAsync` antes de enviar (`TurnAttachments` → `AiTurnAttachments`); las imágenes como `data:` (la URL de un recurso puede ser
  de otra instalación).
- **Foco y scroll**: **al desactivar la caja, `ActiveControl = null`** (`StatusProcessing`): si no, el foco pasaba al WebView2, entraba en el
  primer `<summary>` y la página subía. Una imagen toma su altura al cargarse: la página vuelve a bajar en su `load` (pruébalo con una foto,
  no con una imagen lisa). El razonamiento va plegado (`AiChatHtml`; `replaceLast` lo deja abierto entre repintados); la actividad, bajo la
  respuesta (`AiChatWebRenderer.ShowActivity`).
- **Internet**: `WebSearch` (apagada en `RestartAIAssistant` y al abrir una sesión); `RunTurnAsync` añade `AiWebSearch.ToolsFor`; botón
  **Internet** creado en código, solo con `SupportsWebSearch`.
- **Guía**: `KNoteAIAssistantCtrl.GetGuideAsync` (sin proveedor, como si el modelo no viera imágenes). La bienvenida va en la página del
  chat (`AiChatHtml.Welcome`, fuera de `#chat`; `append` la quita), y la página empieza arriba (con turnos, por el final) cuando `ShowResultAsync` la carga sin turnos; sus botones envían
  `knt-example:...` y `knt-guide` → `AiChatWebRenderer.ExampleChosen`/`GuideRequested`. El menú **?** (creado en código, fuera de
  Options, que se desactiva mientras responde) con F1, y el enlace, abren `Views/AiAssistantGuideForm` (no modal, uno por ventana, sin
  scripts: `AiChatHtml.GuidePage`).
- **Contexto en la ventana KNote Atlas** (*AI personalization*): los botones según el rol del comando (`Store.Security.IsAuthorized`); «Open
  in the editor» abre el `NoteEditorCtrl` de siempre y la ventana se refresca con su `SavedEntity`. `Views/AiPromptViewForm` es «See
  KNote's» y, en el asistente, *View* › «What the AI receives».
- `SetChatClientForTesting` y `AiChatClientFactory.ResolveApiKey` son `internal` para los tests (`InternalsVisibleTo`).
