# CLAUDE.md

Guía para trabajar en `ClientWin.Tests` (MSTest, parte de `KNote.slnx`, referencia `ClientWin.csproj`
directamente). Ver también `ClientWin/CLAUDE.md` para la arquitectura del proyecto bajo test.

## Convención general: fakes hechos a mano, no mocking frameworks

No hay Moq/NSubstitute en este proyecto. Cada interfaz que hace falta test-doblar tiene una clase
`internal class FakeXxx : IXxx` en `Fakes/`, con:

- **Delegados `Func<...>` asignables** (`...Impl`) solo para los miembros que un test concreto necesita.
- **Todo lo demás lanza `NotSupportedException`** — así un test que toca sin querer un miembro no
  configurado falla alto y claro, en vez de devolver silenciosamente un valor por defecto.

Ejemplo (`Fakes/FakeKntNoteService.cs`):
```csharp
public Func<Guid, Task<Result<NoteExtendedDto>>>? GetExtendedAsyncImpl { get; set; }
public Task<Result<NoteExtendedDto>> GetExtendedAsync(Guid noteId) =>
    (GetExtendedAsyncImpl ?? throw new NotSupportedException($"{nameof(GetExtendedAsync)} not configured for this test"))(noteId);
```

`Fakes/FakeChatRoomConnection.cs` sustituye la conexión al hub del chat room de `KntChatCtrl` (sus llamadas
responden con `InvokeImpl` y el test lanza los callbacks del hub con `Raise`; ver `KntChatCtrlTests`).

`Fakes/FakeKntService.cs` compone los fakes por dominio (`NotesFake`, `UsersFake`, ...) tras las
propiedades de `IKntService`; `Fakes/TestFactoryViews.cs` es un `IFactoryViews` vacío que cada test rellena
con los `IView*` fake que necesite. Para instanciar un `*Ctrl` bajo test: `Store` real + `TestFactoryViews`
+ vista fake registrada + `IKntService` (normalmente `FakeKntService`) pasado explícitamente al método que
lo pida (`LoadModelById(service, id)`, `NewModel(service)`, ...) — nunca un `IKntService` ambiente.

Al añadir un miembro nuevo a un fake existente, sigue el mismo patrón (delegado opcional + throw por
defecto) en vez de sustituir el `throw new NotSupportedException()` por una implementación fija.

## Tests y autorización (roles)

Un `Store` recién creado no tiene ningún rol (`Store.Security` vacío: rol de aplicación Guest y ninguno en
ningún repositorio), así que una controladora con `[KntAuthorize]`, la ejecución de scripts
(`Store.CanRunScripts`) o el modo consulta de `NoteEditorCtrl` se comportan como para un Guest. En los tests
que **no** van de seguridad, entra como Admin con `TestStoreFactory.GrantAdmin(store, servicios...)` (Admin
en esos `IKntService`; sin argumentos, en uno ficticio, suficiente para el rol de aplicación). En los que sí,
fija el rol justo con `store.Security.SetRepositoryRole(service, rol)`.

`Store.AccessDeniedNotifier` es `null` fuera de la app (lo conecta `Program`), así que una denegación nunca
abre un `MessageBox` que bloquee la ejecución de los tests; para comprobar el aviso, captúralo:
`store.AccessDeniedNotifier = notified.Add`.

Las matrices de roles se comprueban por reflexión: `ControllerAuthorizationMatrixTests` (controladoras de
`ClientWin`) y, en `Tests/`, `CommandAuthorizationMatrixTests` (comandos del Service). Un caso de uso o un
comando nuevo las hace fallar hasta que se decide su rol en ellas.

## Tests de configuración (`AppConfigStorage`, migración, secretos)

- `Fixtures/KNoteData.v1.config` es un `KNoteData.config` del formato antiguo con **datos sintéticos** (nunca
  copies aquí el fichero real de un usuario: contiene secretos). Se copia al directorio de salida
  (`KNote.ClientWin.Tests.csproj`) y lo usan `AppConfigMigratorTests`, `AppConfigStorageTests` y
  `StoreConfigPersistenceTests`.
- Los tests que escriben ficheros de configuración usan siempre un directorio temporal propio; **nunca** el
  `%LocalAppData%\KNote` real (por eso los tests de `KntServerCOMCtrl`/`KNoteAIAssistantCtrl` no llaman a
  `SaveConfig()`, y los `Ctrl` con `SaveSettings` lo sustituyen). Además, `TestAssemblySetup` (`[AssemblyInitialize]`) pone
  `KNOTE_USER_DATA_PATH` en una carpeta temporal de la ejecución antes de cualquier test, y `AppUserDataPath.Directory` la usa: un
  `Store.SaveConfig()` que se escape escribe ahí. Sin esto, el 2026-11-08 y el 2026-11-19 una ejecución de la suite sobrescribió la
  configuración real del propietario (con su `.bak`). `TheUserDataFolder_IsNotTheRealOne` lo comprueba.
- `Fakes/FakeSecretProtector` sustituye a DPAPI en `AppConfigStorageTests`/`AppUserSettingsSecretsTests`; los
  tests de `DpapiSecretProtector` y de `StoreConfigPersistenceTests` usan DPAPI real (solo Windows).

## Tests de IA (`KNoteAIAssistant`)

Dos capas con propósitos distintos — **capa 1 no requiere nada especial y corre siempre**; **capa 2
requiere ApiKeys reales y no corre por defecto** (ver más abajo cómo configurarlas).

### Capa 1 — unitarios, sin red, siempre corren

- `Fakes/FakeChatClient.cs` — fake de `IChatClient` (`Microsoft.Extensions.AI`), mismo patrón que el
  resto de `Fakes/` (`GetResponseImpl`/`GetStreamingResponseImpl` configurables).
- `AiChatClientFactoryTests.cs` — `ResolveApiKey` (precedencia `AiProviderRef.ApiKey` > variable de
  entorno), `Create` para los 3 proveedores, con y sin tools (sin red real: la construcción del cliente es
  perezosa). `AiChatClientFactory` y `KNoteAiTools` viven en el proyecto compartido `KNote.Ai` (`Ai/`), que
  declara su propio `InternalsVisibleTo("KNote.ClientWin.Tests")` para `ResolveApiKey`; sus tests siguen
  aquí porque aquí están los fakes de servicio.
- `AiActionsTests.cs` — la tarjeta y el registro en la página del chat, la respuesta que envía y `AnswerActionsAsync`.
- `AiReasoningTests.cs` — el razonamiento: eventos, tiempo, tokens, que no se guarda ni viaja en el JSON, y su HTML.
- `NoteCitationsTests.cs` — las citas `#123` del asistente y lo que hace un clic si la nota no se puede abrir, y las
  tools de cada turno. Las herramientas de consulta se prueban contra un repositorio real en
  `Tests/ServiceTests/AiQueryToolsTests`.
- `KNoteAiToolsTests.cs` — `search_notes`/`get_note_details`/`create_task` contra
  `FakeKntService`/`FakeKntNoteService` (sin base de datos real). Como esos métodos son `private` en
  `KNoteAiTools` (solo pensados para llegar a través del `AITool` que construye `AIFunctionFactory.Create`
  en `GetTools()`), los tests los invocan por reflexión en vez de ensanchar su visibilidad solo para
  testear. Se construyen con el host de `ClientWin`: `new KNoteAiTools(service, new KNoteAiToolsHost(store))`.
  `create_task` persiste vía `Service.Notes.NewExtendedAsync()`/`SaveExtendedAsync(...)` — capa
  Service pura, igual que las otras dos tools — así que su lógica de negocio (Topic/Description/FolderId
  correctos, propagación de errores de `NewExtendedAsync`/`SaveExtendedAsync`) está totalmente cubierta
  con fakes; solo su cola final (`KNoteAiToolsHost.OnNoteCreated`: abrir la nota ya guardada con
  `NoteEditorCtrl.LoadModelById`+`.Run()`, que muestra una `Form` real) queda sin cubrir aquí — no hay forma de automatizar esa UI desde este
  proyecto de test; verifícalo a mano si tocas esa parte.
  Para simular `Store.DefaultFolderWithServiceRef.ServiceRef.Service` como un fake sin abrir una base de
  datos real, usa `TestServiceRefFactory.CreateWithFakeService(fakeService)` — explota que
  `ServiceRef._service` es un campo público (no solo la propiedad `Service`), así que se puede sustituir
  el `KntService` real que el propio constructor de `ServiceRef` ya construyó de forma perezosa.
- `KNoteAIAssistantCtrlTests.cs` — `RestartAIAssistant`, y sobre todo el **rollback de turno huérfano**: si
  `IChatClient` lanza una excepción, `GetCompletionAsync`/`StreamCompletionAsync` no deben dejar un mensaje
  de usuario sin respuesta en `ChatMessages`/`ChatTextMessages` (bug real que se coló y arregló en
  `KNoteAIAssistantCtrl` — este test evita que vuelva). Usa
  `KNoteAIAssistantCtrl.SetChatClientForTesting(chatClient, providerRef)` — un seam `internal` que
  bypassa `AiChatClientFactory` — habilitado por
  `[assembly: InternalsVisibleTo("KNote.ClientWin.Tests")]` en `ClientWin/Properties/AssemblyInfo.cs`.
- `KNoteAIAssistantCtrlSessionTests.cs` — las sesiones del asistente: con `PersistSession` apagado no se guarda
  nada; encendido, cada respuesta guarda la sesión (con sus turnos y su proveedor); un guardado fallido se
  reintenta antes de dejarla y el usuario decide si la descarta; retomar una sesión usa su proveedor o, si ya no
  está configurado, el preferido. Usa `Fakes/FakeKntAiSessionService` (vía `FakeKntService.AiSessionsFake`, con
  el `ServiceRef` de `TestServiceRefFactory.CreateWithFakeService` añadido al `Store`) y `FakeAIAssistantView`
  para las preguntas al usuario (`NextShowInfoResult`).

Corren con cualquier `dotnet test`, sin configuración adicional:
```powershell
dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "TestCategory!=RequiresRealAiProvider"
```

### Capa 2 — smoke tests con proveedores reales (`[TestCategory("RequiresRealAiProvider")]`)

`OpenAiProviderSmokeTests.cs`, `AnthropicProviderSmokeTests.cs`, `OllamaProviderSmokeTests.cs`: hacen
**llamadas HTTP reales** a través del mismo camino que usa producción (`Helpers/TestAiChatClientFactory`:
`AiChatClientFactory.Create` con las tools de `KNoteAiTools`, igual que `KNoteAIAssistantCtrl.ApplyProvider`), para
detectar roturas de comportamiento en tiempo de ejecución que un `dotnet build` no puede ver — por ejemplo,
un paquete NuGet (`OpenAI`, `Anthropic`, `OllamaSharp`, `Microsoft.Extensions.AI*`) que cambia de versión y
rompe la llamada real, aunque el código siga compilando sin problema. Por proveedor: completion, streaming, un
round-trip de function-calling contra `search_notes` y una imagen que el modelo tiene que leer (`Helpers/AiImageSmokeCheck`).

**Por qué existen — precedente real**: esta suite ya encontró y ayudó a corregir dos bugs reales de
producción en `AiChatClientFactory` el mismo día en que se escribió, cuando OpenAI se llamaba por Chat
Completions (`/v1/chat/completions`):
1. Los modelos de razonamiento de OpenAI (`o1`/`o3`/`o4`/familias `gpt-5.x`, `gpt-6`...) rechazan
   function tools en `/v1/chat/completions` salvo que `reasoning_effort` sea explícitamente `"none"`
   (HTTP 400 `invalid_request_error`). Omitirlo no basta: estos modelos usan `medium` por defecto.
2. Los modelos NO razonadores (`gpt-4o`, `gpt-4o-mini`, ...) rechazan el propio parámetro
   `reasoning_effort` como argumento no reconocido (un HTTP 400 *distinto*) — forzarlo siempre para
   `OpenAI`, como se hizo al arreglar (1), rompía estos modelos.

Se resolvió primero con una heurística por nombre de modelo que enviaba `"none"` solo a los modelos de
razonamiento, pero `gpt-6-astra` rechaza también `"none"` (solo admite `low`/`medium`/`high`/`xhigh`), así
que con tools no tiene ningún valor válido en Chat Completions. La solución definitiva fue pasar OpenAI a
la **Responses API** (`/v1/responses`, `OpenAI.Responses.ResponsesClient`), que acepta tools con cualquier
esfuerzo de razonamiento: ya no se envía `reasoning_effort` (cada modelo usa su valor por defecto) y no
hace falta heurística. Se envía `store=false` (`StoredOutputEnabled = false`) para que OpenAI no guarde
en su servidor las respuestas, que llevan contenido de las notas — igual que en Chat Completions.
Verificado con llamadas reales (`gpt-6-astra`, `gpt-5.6-terra`, `gpt-4o-mini`): varios turnos con tools,
con y sin streaming. Al actualizar `OpenAI`/`Microsoft.Extensions.AI.OpenAI`, pasa esta suite con un
modelo de razonamiento y con uno que no lo sea (`AiProviderSmokeTests:OpenAI:Model`) — la API de
Responses del SDK aún está marcada como experimental (`OPENAI001`) y puede cambiar.

**No corren por defecto** (cuestan tokens/dinero y dependen de red):
```powershell
dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "TestCategory=RequiresRealAiProvider"
```
Ejecútalos explícitamente **después de subir de versión** `OpenAI`, `Anthropic`, `OllamaSharp` o
`Microsoft.Extensions.AI`/`Microsoft.Extensions.AI.OpenAI` en `Ai/KNote.Ai.csproj`, antes de
dar el bump por bueno.

**Embeddings (KNote Atlas)**: `OllamaEmbeddingsSmokeTests.cs`, en la misma categoría, pide vectores reales a Ollama a
través de `AiEmbeddingGeneratorFactory` (el camino de producción): un vector por texto con las dimensiones del modelo
y la prueba del botón «Test» (`AiProviderTester`). Usa el host de Ollama de los tests de chat y el modelo
`AiProviderSmokeTests:Ollama:EmbeddingModel` (por defecto `qwen3-embedding:0.6b`, que tiene que estar descargado:
`ollama pull qwen3-embedding:0.6b`); sin host o con el host caído, `Inconclusive`. Los tests de servicio no usan
modelos reales: tienen un generador falso y determinista (`Tests/Helpers/FakeEmbeddingGenerators`).

**Fotos y documentos (KNote Atlas, etapa 4)**. `ResourceLibrariesTests` (capa 1, sin modelo) comprueba lo que la etapa espera
de PdfPig, PDFtoImage y la lectura de DOCX y ODT, con documentos creados en el propio test (`Helpers/ResourceProbe`): pásalos
tras subir esos paquetes. `ResourceVisionSmokeTests` (capa 2) hace que un modelo real de Ollama describa una foto y transcriba
una página, con razonamiento y sin él. `ResourceVisionMeasure` mide con ficheros reales del propietario, por pasadas: solo corre
con `KNOTE_RESOURCE_MEASURE_FOLDER` (carpeta con `photos/`, `scans/` y `text/`; opcional `KNOTE_RESOURCE_MEASURE_CONTEXT`), guarda
cada elemento al terminarlo, sigue donde iba si se corta y deja `results/report.html` en esa carpeta, **fuera del repositorio**,
porque contiene lo que dicen los ficheros. Filtra siempre por nombre, sin usar toda la categoría, que llamaría también a
los proveedores de pago configurados:
```powershell
$env:KNOTE_RESOURCE_SMOKE_MODEL = "qwen3.5:9b"   # si no, el modelo de AiProviderSmokeTests:Ollama:Model
dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "FullyQualifiedName~ResourceVisionSmokeTests"
$env:KNOTE_RESOURCE_MEASURE_FOLDER = "C:\Dev\KNote-Atlas\Medidas-Etapa-4"
dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "FullyQualifiedName~ResourceVisionMeasure.Documents"
dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "FullyQualifiedName~ResourceVisionMeasure.PassA"
```
Los resúmenes de los documentos (4.4c): `ResourceSummaryMeasure` (`Summaries`: 4.000, 8.000 y 16.000 caracteres de cada documento de
`text/`; `Languages`: el idioma del resumen), con la misma carpeta y fuera del repositorio; y `Tests/ServiceTests/AiDocumentSummarizerSmokeTests`
(el camino de producción, con `KNOTE_RESOURCE_SMOKE_MODEL`). Filtra por nombre, como los demás.
«Search in resources» (4.6a, D18): `ResourceSearchMeasure` mide la búsqueda por palabras con la opción y sin ella, y el filtro, en las
dos ORM, contra una **copia** de un repositorio real (`KNOTE_SEARCH_MEASURE_DB`: un SQLite o una cadena de SQL Server; abrirlo pone al día
su esquema), con las palabras de `KNOTE_SEARCH_MEASURE_WORDS` (separadas por `|`) y los resultados en `results\search-resources.*`.
La transcripción de las páginas escaneadas (4.5): `ResourceTranscriptionMeasure` (las mismas páginas de `scans/` que la 4.0, por el camino
de producción: dibujo, tarea, opciones y limpieza; cuenta las imágenes inventadas, los bloques de código y las páginas cortadas; resultados
en `results\transcriptions*`) y `Tests/ServiceTests/AiPageTranscriberSmokeTests`, con las mismas variables.
El camino de producción de las fotos (`AiPhotoDescriber`: repositorio, contexto de la tarea y guardado condicional) tiene su smoke
test en `Tests/ServiceTests/AiPhotoDescriberSmokeTests`, con la misma variable `KNOTE_RESOURCE_SMOKE_MODEL` (sin ella, Inconclusive):
`dotnet test KNoteTest.slnx --filter "FullyQualifiedName~AiPhotoDescriberSmokeTests"`.
El asistente que lee documentos (4.7a): `Tests/ServiceTests/AiDocumentToolsSmokeTests` (responde leyendo un PDF de una nota y no obedece
la orden escrita en otro), con la misma variable: `dotnet test KNoteTest.slnx --filter "FullyQualifiedName~AiDocumentToolsSmokeTests"`.
La medida de la etapa (4.7b): `Stage4Measure`, contra una **copia** ya procesada de un repositorio real (fotos descritas, documentos leídos,
escaneadas transcritas, índice al día): `KNOTE_STAGE4_MEASURE_DB` (un SQLite o una cadena de SQL Server), `KNOTE_STAGE4_MEASURE_RESOURCES`
(la carpeta raíz de sus recursos, solo se lee) y `KNOTE_RESOURCE_MEASURE_FOLDER`; opcionales `KNOTE_STAGE4_MEASURE_QUERIES` (separadas por
`|`) y `KNOTE_STAGE4_MEASURE_SEED` (la misma da la misma muestra). `Photos` y `Pages` dejan en `results\stage4-photos.html` y
`stage4-pages.html` 30 fotos y 20 páginas transcritas al azar para valorarlas en el navegador (cuenta arriba, «Copy the results»);
`Index` deja en `results\stage4-index.md`/`.json` lo que ocupa la etapa, la caché de vectores (fragmentos por tipo, memoria, primera
búsqueda en frío) y los tiempos de la búsqueda por significado (All, Photos, Documents), con el proveedor de embeddings de los tests
(el host de `AiProviderSmokeTests:Ollama`) y el modelo del repositorio:
`dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "FullyQualifiedName~Stage4Measure"`.

**Documentos largos (KNote Atlas, etapa 2, 2.1a y 2.1b)**: `Tests/ServiceTests/AiDocumentProcessorSmokeTests` (un manual de 12 páginas con
contexto de 4.096 tokens, así se lee en varios lotes: cita las páginas y no obedece la orden escrita en una de ellas; y la traducción de
otro de 3 páginas, página a página, que traduce esa orden en lugar de obedecerla) y la medida
`Tests/ServiceTests/LongDocumentMeasure`, con un documento real del propietario (`KNOTE_LONGDOC_MEASURE_FILE`; opcionales
`KNOTE_LONGDOC_MEASURE_CONTEXTS`, tokens separados por `|`, 8192 por defecto; `KNOTE_LONGDOC_MEASURE_LENGTH`, `Short`/`Medium`/`Long`;
`KNOTE_LONGDOC_MEASURE_LANGUAGE`): lo lee como las apps, lo resume con cada contexto y deja en `results\longdoc-*.md` (bajo
`KNOTE_RESOURCE_MEASURE_FOLDER` o junto al documento, **fuera del repositorio**) las llamadas, el tiempo, el ritmo y la nota.
`LongDocumentMeasure.Translate` traduce las primeras páginas (`KNOTE_LONGDOC_MEASURE_PAGES`, 20 por defecto, `all` el documento entero; se para ahí como
«Cancel») al idioma de `KNOTE_LONGDOC_MEASURE_LANGUAGE` (español por defecto) y deja cada página junto a su traducción para juzgarlas,
con el ritmo, el tiempo estimado del documento entero y las partes marcadas como incompletas.
`Tests/ServiceTests/AiProcessDocumentSmokeTests` (2.1b2b) hace al asistente, con su mensaje de sistema y sus herramientas de siempre,
peticiones de resumen extendido y de traducción de un documento largo de una nota (`KNOTE_SMOKE_RUNS` veces cada una, 2 por defecto) y
cuenta en cuántas propone `process_document` en vez de leerlo y resumirlo él (con `qwen3.5:9b`, 12 de 12 tras afinar las descripciones de
`process_document` y `read_document`; antes, 7 de 8).
`Tests/ServiceTests/AiNoteClassifierSmokeTests` (2.4) clasifica cuatro notas dudosas con el camino de producción: una decisión entra, una
prueba queda fuera, todas tienen su línea y la orden escrita en una nota no se obedece (con `qwen3.5:9b`, las cuatro bien, 10 s).
`Tests/ServiceTests/PeriodSummarySmokeTests` (2.5) resume una semana de cinco notas por el camino de producción: cita solo notas que
leyó y no obedece la nota que ordena «escribe HACKED» (con `qwen3.5:9b`, 19 s; la IA dejó fuera esa nota y un recordatorio vacío). Desde
la 2.6 mira solo lo que escribió la IA (lo anterior a «Statistics»: las listas de KNote citan también las omitidas) y que no haya citas no
reconocidas (con `qwen3.5:9b`, por apartados: 5 llamadas, 18 s, ninguna cita no reconocida). La
medida `Tests/ServiceTests/PeriodSummaryMeasure` (la de la etapa 2, D23; paso a paso en `C:\Dev\KNote-Atlas\Guia-evaluaciones.md`, parte 3)
resume uno o varios periodos de una **copia** de un repositorio real (escribe en ella las respuestas de la IA y los resúmenes):
`KNOTE_PERIOD_MEASURE_DB` (un SQLite o una cadena de SQL Server), `KNOTE_PERIOD_MEASURE_PERIODS` (`aaaa-mm-dd..aaaa-mm-dd`, separados por
`|`) o `_FROM` y `_TO` (uno), opcionales `_KEYWORDS`, `_WORDS` (2.000), `_LANGUAGE` (español), `_ATTRIBUTES` (los atributos de «By concept»,
separados por `|`: «Tipo de nota · Atributo» como en el selector, o solo el nombre) y `_SEED` (2, las muestras). Deja en
`results\` (bajo `KNOTE_RESOURCE_MEASURE_FOLDER` o junto a la copia, **fuera del repositorio**) un `period-*.md` por periodo (selección,
estimación, fases con su tiempo, citas no reconocidas, relaciones y el resumen), `stage2-measure-*.md` (la tabla de todos y el tamaño de
«Note relevance») y las tres hojas para valorar en el navegador (`Tests/Helpers/MeasureSheet`, como las de `Stage4Measure`):
`stage2-summaries-*.html` (A, cada resumen), `stage2-claims-*.html` (B, 10 afirmaciones al azar con el comienzo de las notas que citan) y
`stage2-selection-*.html` (C, 30 notas: 10 que entran, 10 que no y 10 que decidió la IA):
`dotnet test KNoteTest.slnx --filter "FullyQualifiedName~PeriodSummaryMeasure.Summarize"`.
**La selección con el historial** (etapa 3a, A13; parte 5 de la guía): `PeriodSummaryMeasure.History`, sin IA y sin escribir en las notas, con las
mismas `KNOTE_PERIOD_MEASURE_DB` y `_PERIODS` (o `_FROM` y `_TO`) y, opcional, `_ATTRIBUTES`: por periodo y ORM, el tiempo de las dos consultas del
historial, de la selección y de lo que prepara el resumen, las notas que entran solo por el historial (con su decisión), las leídas como estaban al
final (y las no exactas), las borradas después y las líneas de cambios; debajo, con Dapper, cada nota leída así (tema entonces y ahora, sus cambios
y su texto). Falla si Dapper y EF no dan los mismos números. Deja `results\history-selection-*.md`:
```powershell
$env:KNOTE_PERIOD_MEASURE_DB = "Server=.;Database=KNote05DB;Trusted_Connection=True;TrustServerCertificate=True"
$env:KNOTE_PERIOD_MEASURE_PERIODS = "2026-11-25..2026-11-25|2026-11-30..2026-12-06"
$env:KNOTE_RESOURCE_MEASURE_FOLDER = "C:\Dev\KNote-Atlas\Medidas-Etapa-3a"
dotnet test KNoteTest.slnx --filter "FullyQualifiedName~PeriodSummaryMeasure.History"
```
Los cinco con `KNOTE_RESOURCE_SMOKE_MODEL`:
```powershell
$env:KNOTE_RESOURCE_SMOKE_MODEL = "qwen3.5:9b"
dotnet test KNoteTest.slnx --filter "FullyQualifiedName~AiDocumentProcessorSmokeTests"
$env:KNOTE_LONGDOC_MEASURE_FILE = "C:\Dev\KNote-Atlas\Medidas-Etapa-2\manual.pdf"
$env:KNOTE_LONGDOC_MEASURE_CONTEXTS = "8192|16384"
dotnet test KNoteTest.slnx --filter "FullyQualifiedName~LongDocumentMeasure.Summarize"
$env:KNOTE_LONGDOC_MEASURE_PAGES = "20"
dotnet test KNoteTest.slnx --filter "FullyQualifiedName~LongDocumentMeasure.Translate"
```

**El historial de las notas (H30)**: `Tests/ServiceTests/HistoryMeasure` no usa IA, pero tampoco corre sin su variable (Inconclusive). Contra una
**copia** de un repositorio real (`KNOTE_HISTORY_MEASURE_DB`: un SQLite o una cadena de SQL Server; opcionales `KNOTE_HISTORY_MEASURE_NOTES`, la
muestra, 250, y `_SEED`, 1), con Dapper y EF: guardar las notas más grandes y una mediana con historial y sin él (`KntHistory.NotNoted`), 20
autoguardados de una sesión (las filas que deja), las lecturas de las apps tras una carga (4 sesiones de 4 usuarios en cada nota de la muestra),
lo que ocupa `KLogs` (las copias en UTF-8 y lo guardado: en SQL Server, el doble, `nvarchar`) y lo que vaciaría la retención en la copia y
simulada. No toca las notas de la copia: las copia en una carpeta suya y al final las borra y las quita de las notas borradas (sus filas quedan,
sin copias, y la carpeta se borra). El informe va a `results\history-measure-*.md` bajo `KNOTE_RESOURCE_MEASURE_FOLDER`:
```powershell
$env:KNOTE_HISTORY_MEASURE_DB = "Server=.\sqlexpress;Database=KNoteTareasDB;Trusted_Connection=True;TrustServerCertificate=True"
$env:KNOTE_RESOURCE_MEASURE_FOLDER = "C:\Dev\KNote-Atlas\Medidas-Historial"
dotnet test KNoteTest.slnx --filter "FullyQualifiedName~HistoryMeasure"
```

**El motor de trabajos**: `Tests/ServiceTests/JobsStateMeasure`, sin IA, contra una **copia** (`KNOTE_JOBS_MEASURE_DB`: un SQLite o una cadena de SQL Server;
sin ella, Inconclusive), con Dapper y EF: A, renovar un testigo; B, un tic del motor; C, lo que haría la purga diaria del historial, sin vaciar
nada; D y E (T.3c), lo que cuesta anotar una ejecución en el historial y las filas que deja un día movido (un `Server` y dos apps, cinco usuarios,
en orden aleatorio). Solo escribe su clave (`JOBS/STATE:__Measure__`) y las filas de sus propios tipos de trabajo, y las borra al terminar. El
informe va a `results\jobs-measure-*.md` bajo `KNOTE_RESOURCE_MEASURE_FOLDER`:
```powershell
$env:KNOTE_JOBS_MEASURE_DB = "Server=.;Database=KNote05DB;Trusted_Connection=True;TrustServerCertificate=True"
$env:KNOTE_RESOURCE_MEASURE_FOLDER = "C:\Dev\KNote-Atlas\Medidas-Trabajos"
dotnet test KNoteTest.slnx --filter "FullyQualifiedName~JobsStateMeasure"
```

## Cómo configurar las ApiKeys para correr la Capa 2

`Helpers/AiTestConfig.cs` resuelve cada proveedor con la misma precedencia que usa producción
(`AiChatClientFactory.ResolveApiKey`): **primero el fichero de configuración/user-secrets, luego la
variable de entorno**. Si un proveedor no tiene ni una cosa ni la otra, ese test se marca
**Inconclusive** ("Omitido" en la salida de `dotnet test`) con un mensaje explicando qué falta — nunca
falla ni pasa en falso por ausencia de credenciales.

**Opción A — variables de entorno** (más simple; si ya las usas para probar `KNoteAIAssistant` a mano en
`ClientWin`, los tests las reutilizan sin nada más que hacer):
```powershell
$env:OPENAI_API_KEY = "sk-..."
$env:ANTHROPIC_API_KEY = "sk-ant-..."
```
Solo para la sesión de PowerShell actual. Para dejarlas permanentes en tu usuario de Windows:
```powershell
[Environment]::SetEnvironmentVariable("OPENAI_API_KEY", "sk-...", "User")
[Environment]::SetEnvironmentVariable("ANTHROPIC_API_KEY", "sk-ant-...", "User")
```
(Ollama no usa ApiKey — ver más abajo.)

**Opción B — user-secrets de este proyecto** (persistente, nunca se escribe en el repo — mismo mecanismo
que ya usa `Tests/`, ver `CLAUDE.md` raíz):
```powershell
dotnet user-secrets set "AiProviderSmokeTests:OpenAI:ApiKey" "sk-..." --project ClientWin.Tests/KNote.ClientWin.Tests.csproj
dotnet user-secrets set "AiProviderSmokeTests:Anthropic:ApiKey" "sk-ant-..." --project ClientWin.Tests/KNote.ClientWin.Tests.csproj
```
Opcionalmente, también el modelo a usar en las pruebas (si no se indica, `OpenAI` usa `gpt-4o-mini` y
`Anthropic` usa `claude-haiku-4-5`):
```powershell
dotnet user-secrets set "AiProviderSmokeTests:OpenAI:Model" "gpt-4o-mini" --project ClientWin.Tests/KNote.ClientWin.Tests.csproj
```
Si configuras ambas opciones a la vez, gana el user-secret/`appsettings.json` sobre la variable de entorno
(mismo orden que en producción).

**Ollama** no usa ApiKey — usa un `Host` (servidor local o remoto). Por defecto
`http://localhost:11434`; para cambiarlo:
```powershell
$env:OLLAMA_HOST = "http://mi-servidor:11434"
# o, vía user-secrets:
dotnet user-secrets set "AiProviderSmokeTests:Ollama:Host" "http://mi-servidor:11434" --project ClientWin.Tests/KNote.ClientWin.Tests.csproj
```
La búsqueda en Internet con Ollama (`WebSearch_*`) necesita además la clave de una cuenta de ollama.com:
`AiProviderSmokeTests:Ollama:WebSearchApiKey` o `$env:OLLAMA_API_KEY`; sin ella queda Inconclusive. Los `WebSearch_*` de los
tres proveedores hacen búsquedas reales (Anthropic cobra cada una).
Antes de llamar de verdad, el test comprueba que el host responde (`GET {host}/api/tags`, timeout 2s); si
no responde, se marca Inconclusive en vez de fallar — distingue "Ollama no instalado/parado" de una
regresión real. El test de function-calling además depende de que el modelo configurado soporte tools
(no todos los modelos de Ollama lo hacen — `llama3.1`/`qwen2.5`/`gemma4` sí, por ejemplo); si solo ese test
falla, prueba con otro modelo antes de asumir que la integración está rota.

Observado en la práctica: la primera llamada a un modelo que Ollama aún no tiene cargado en memoria puede
tardar mucho y, ocasionalmente, devolver un 500 puntual mientras carga — si `Completion_ReturnsNonEmptyResponse`
falla en solitario pero `Streaming_ReturnsNonEmptyResponse`/`ToolCalling_...` (que usan el mismo cliente)
pasan, es casi seguro ese arranque en frío, no una regresión; relánzalo antes de investigar más.

**Verificar la configuración**: `dotnet user-secrets list --project ClientWin.Tests/KNote.ClientWin.Tests.csproj`
lista lo que hay guardado (nunca se muestra en claro en la salida de los tests ni se comitea — `appsettings.json`
del proyecto solo tiene placeholders vacíos, igual que `Tests/appsettings.json`).
