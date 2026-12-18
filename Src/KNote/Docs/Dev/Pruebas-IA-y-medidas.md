# Pruebas con modelos reales y medidas

Dos familias que **no corren por defecto**:
- los **smoke tests** con proveedores de IA reales (`[TestCategory("RequiresRealAiProvider")]`, y los `*SmokeTests` de `Tests/ServiceTests`);
- las **medidas**, que solo corren con su variable de entorno (sin ella, `Inconclusive`).

**Filtra siempre por nombre** (`--filter "FullyQualifiedName~..."`), nunca por toda la categoría, que llamaría también a los proveedores de
pago configurados. Las medidas corren contra una **copia** de un repositorio real, nunca contra el original, y dejan sus resultados **fuera
del repositorio** (bajo `KNOTE_RESOURCE_MEASURE_FOLDER`), porque contienen lo que dicen las notas. Los pasos a mano y los resultados están
en `C:\Dev\KNote-Atlas\Guia-evaluaciones.md`.

## Smoke tests de chat (`ClientWin.Tests`)

- `OpenAiProviderSmokeTests`, `AnthropicProviderSmokeTests` y `OllamaProviderSmokeTests` llaman por el camino de producción
  (`Helpers/TestAiChatClientFactory`: `AiChatClientFactory.Create` con las herramientas de `KNoteAiTools`). Prueban completion, streaming,
  una llamada a `search_notes` y una imagen (`Helpers/AiImageSmokeCheck`).
- `WebSearch_*` hacen búsquedas reales (Anthropic cobra cada una).
- Existen para detectar lo que un `dotnet build` no ve: un paquete (`OpenAI`, `Anthropic`, `OllamaSharp`, `Microsoft.Extensions.AI*`) que
  sigue compilando pero rompe la llamada real.
- **Pásalos después de subir cualquiera de esos paquetes** en `Ai/KNote.Ai.csproj`, antes de dar la versión por buena:

  ```powershell
  dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "TestCategory=RequiresRealAiProvider"
  ```
- **Por qué OpenAI va por la Responses API** (`/v1/responses`, `ResponsesClient`): en Chat Completions no había un valor de
  `reasoning_effort` válido para todos los modelos con herramientas.
  - Los modelos que razonan exigían `"none"`.
  - Los que no razonan rechazaban el parámetro.
  - `gpt-6-astra` rechaza también `"none"`.

  Responses acepta herramientas con cualquier esfuerzo. Por eso no se envía `reasoning_effort` y sí `store=false`
  (`StoredOutputEnabled = false`), para que OpenAI no guarde las respuestas, que llevan contenido de las notas. Esa API del SDK sigue
  marcada como experimental (`OPENAI001`).
- **Al actualizar `OpenAI` o `Microsoft.Extensions.AI.OpenAI`**, prueba con un modelo que razona y con otro que no
  (`AiProviderSmokeTests:OpenAI:Model`).
- **Embeddings**: `OllamaEmbeddingsSmokeTests` usa `AiEmbeddingGeneratorFactory` y `AiProviderTester`, con el modelo
  `AiProviderSmokeTests:Ollama:EmbeddingModel`. Por defecto es `qwen3-embedding:0.6b`, que tiene que estar descargado. Los tests de servicio
  usan un generador falso y determinista (`Tests/Helpers/FakeEmbeddingGenerators`).

## Claves y hosts

- `Helpers/AiTestConfig` aplica la precedencia de producción (`AiChatClientFactory.ResolveApiKey`):
  1. la configuración o los user-secrets del proyecto;
  2. la variable de entorno.
- Sin ninguna de las dos, el test queda `Inconclusive` y dice qué falta.
- Variables: `OPENAI_API_KEY`, `ANTHROPIC_API_KEY`, `OLLAMA_HOST` (por defecto `http://localhost:11434`) y `OLLAMA_API_KEY`, la clave de
  ollama.com para `WebSearch_*`.
- User-secrets (`--project ClientWin.Tests/KNote.ClientWin.Tests.csproj`):
  - `AiProviderSmokeTests:OpenAI:ApiKey` y `:Model` (por defecto `gpt-4o-mini`);
  - `AiProviderSmokeTests:Anthropic:ApiKey` y `:Model` (por defecto `claude-haiku-4-5`);
  - `AiProviderSmokeTests:Ollama:Host`, `:Model`, `:EmbeddingModel` y `:WebSearchApiKey`.

  `dotnet user-secrets list --project ...` muestra lo guardado. **Nunca pongas un secreto en el repositorio**: `appsettings.json` solo tiene
  marcadores vacíos.
- **Ollama**:
  - el test comprueba antes que el host responde (`GET {host}/api/tags`, 2 s); si no, `Inconclusive`;
  - la llamada a herramientas depende de que el modelo las soporte: si solo falla ese test, prueba con otro modelo;
  - **un 500 aislado en `Completion_ReturnsNonEmptyResponse`**, con los demás en verde, suele ser la carga en frío del modelo: relánzalo
    antes de investigar.
  - **un 500 de Ollama en una extracción** (2026-12-12, qwen3.6:35b-a3b, RTX 5080 Laptop): su registro
    (`%LOCALAPPDATA%\Ollama\server*.log`) mostraba que, al sacar el modelo de embeddings para cargar el de 35B (20,9 GB: 12,3 en la GPU
    y 8,4 en la CPU), `llama-server` caía en el arranque con un error de CUDA de la *flash attention* («shared object initialization
    failed», `0xc0000409`). No es de KNote. La causa probable es la falta de memoria virtual (ver «Modelos locales grandes en Ollama»):
    ampliar el archivo de paginación; si se repite, actualizar Ollama y el driver, y `OLLAMA_FLASH_ATTENTION=0`. KNote repite una vez la llamada que falla así (`AiResourceTask.IsTransient`). Ante un 500, el registro
    de Ollama dice la causa antes que el código.
  - **«HttpClient.Timeout of 100 seconds elapsing»** (2026-12-13, `KnowledgeCardMeasure`, qwen3.6:35b-a3b): el cliente de chat de Ollama
    usaba el `HttpClient` por defecto, y un modelo grande con un lote largo tardaba más de 100 s en dar la primera palabra. Ahora usa
    `AiEmbeddingGeneratorFactory.OllamaTimeout` (10 minutos), como los embeddings. Un corte por tiempo es una
    `TaskCanceledException` sin que nadie cancele: los trabajos de la IA (`AiDocumentProcessor`, `AiPeriodSummarizer`,
    `AiKnowledgeExtractor`, `AiKnowledgeWriter`) la terminan en «Failed» (`catch ... when (!cancellationToken.IsCancellationRequested)`);
    antes salía del trabajo como excepción. No se repite: otra espera igual de larga no suele servir.

## Modelos locales grandes en Ollama

Medido el 2026-12-18 con qwen4:35b-a3b (Q4_K_M, MoE) y Ollama 0.40.22 en una RTX 5080 Laptop (16 GB) con 32 GB de RAM. Cómo crear la
variante `qwen4-knote`, en «Modelos locales grandes con Ollama» del manual.

- **El cuello de botella es la lectura, no la memoria del contexto** (131.072 tokens solo ocupan unos 3,3 GB en este modelo): parte de los
  expertos está en la RAM y cada lote del prompt paga un coste fijo. Ollama usa lotes de 512 si el modelo no cabe en la GPU. `num_batch`
  fija `-b` y `-ub` de `llama-server`; KNote no lo envía (solo `num_ctx`, `AiChatClientFactory`), por eso va en la variante.

  | Lote | Textos de ~11.000 tokens | Ficha real (7 llamadas, ~132.000 tokens leídos) |
  |---|---|---|
  | 512 | 450 tok/s | 603 tok/s, 5 min 28 s |
  | 2048 | 662 tok/s | 1.083 tok/s, 4 min 5 s |
  | 4096 | 705 tok/s | sin medir; 1,2 GB más de pesos en la RAM que con 2048 |

  La generación no cambia con el lote (unos 62 tok/s). El día antes, el mismo modelo con 512 leía a unos 165 tok/s, sin causa conocida.
- **El modo de energía apenas cuenta**: la misma ficha, 4 min 15 s en Silent, 4 min 5 s en Rendimiento y 3 min 57 s en Turbo (una ejecución
  de cada uno).
- **La memoria virtual sí**: con el modelo cargado quedaba menos de 1 GB y fallaron 2 de 11 cargas («shared object initialization failed»).
  Con el archivo de paginación fijado en 32 GB no se ha repetido; es la causa probable, no demostrada.
- **Un lote puede llenar el contexto** aunque Ollama lo acepte (32.411 tokens de 32.768) y cortar la respuesta: `AskFittingAsync` lo lee en
  dos mitades (ver `Atlas-documentos-y-resumenes.md`).
- **El modelo de embeddings saca de la GPU al de chat** al indexar la ficha recién escrita: la siguiente tarea vuelve a cargarlo (unos 17 s).
- **Calidad**: para las fichas, `qwen3.5:9b` es mucho más rápido, pero el dueño lo descartó al comparar el resultado.

Para medir, el registro de Ollama basta: `n_ubatch` (el lote), `prompt eval time` (la lectura), `eval time` (la escritura) y
`truncated = 1` (una respuesta cortada por el contexto).

```powershell
Select-String "$env:LOCALAPPDATA\Ollama\server.log" -Pattern 'n_ubatch  ','eval time','truncated = 1','CUDA error' | Select-Object -Last 30 -ExpandProperty Line
```

## Fotos, documentos y resúmenes (KNote Atlas)

Los smoke tests usan `KNOTE_RESOURCE_SMOKE_MODEL` (por ejemplo `qwen3.5:9b`; en `ClientWin.Tests`, si falta, el de
`AiProviderSmokeTests:Ollama:Model`). Sin él, los de `Tests/ServiceTests` quedan `Inconclusive`.

| Prueba | Qué comprueba |
|---|---|
| `ResourceLibrariesTests` (capa 1, `ClientWin.Tests`) | PdfPig, PDFtoImage, DOCX y ODT con documentos creados en el test (`Helpers/ResourceProbe`); pásalo tras subir esos paquetes |
| `ResourceVisionSmokeTests` (`ClientWin.Tests`) | describir una foto y transcribir una página, con razonamiento y sin él |
| `Tests/ServiceTests/AiPhotoDescriberSmokeTests` | el camino de producción de las fotos (contexto y guardado condicional) |
| `AiDocumentSummarizerSmokeTests`, `AiPageTranscriberSmokeTests` | resumen corto y transcripción por el camino de producción |
| `AiDocumentToolsSmokeTests` | el asistente lee un PDF de una nota y no obedece la orden escrita en otro |
| `AiDocumentProcessorSmokeTests` | documento largo en varios lotes (cita páginas, no obedece una orden escrita) y traducción página a página |
| `AiProcessDocumentSmokeTests` | el asistente propone `process_document` en vez de leerlo él (`KNOTE_SMOKE_RUNS`, 2 por defecto) |
| `AiNoteClassifierSmokeTests` | clasifica notas dudosas y no obedece la orden escrita en una nota |
| `PeriodSummarySmokeTests` | resumen de una semana: cita solo notas leídas (lo anterior a «Statistics») y no obedece «escribe HACKED» |
| `ExtractionSmokeTests` | extracción de conocimiento: conceptos pedidos al modelo, cita solo notas leídas (lo anterior a «Sources»), escribe sus partes y no obedece «escribe HACKED»; con el generador de vectores falso, encuentra sobre todo por palabras |

## Medidas

| Medida | Proyecto | Variables | Resultado (`results\`) |
|---|---|---|---|
| `ResourceVisionMeasure` (`.Documents`, `.PassA`…) | `ClientWin.Tests` | `KNOTE_RESOURCE_MEASURE_FOLDER` (con `photos/`, `scans/`, `text/`), opcional `_CONTEXT` | `report.html`; sigue donde iba si se corta |
| `ResourceSummaryMeasure` (`Summaries`, `Languages`) | `ClientWin.Tests` | la misma carpeta | resúmenes por tamaño e idioma |
| `ResourceTranscriptionMeasure` | `ClientWin.Tests` | la misma carpeta y `KNOTE_RESOURCE_SMOKE_MODEL` | `transcriptions*` |
| `ResourceSearchMeasure` | `ClientWin.Tests` | `KNOTE_SEARCH_MEASURE_DB` (abrirla pone al día su esquema), `_WORDS` (separadas por `\|`) | `search-resources.*` |
| `Stage4Measure` (`Photos`, `Pages`, `Index`) | `ClientWin.Tests` | `KNOTE_STAGE4_MEASURE_DB`, `_RESOURCES` (solo lectura), opcionales `_QUERIES`, `_SEED` | `stage4-*.html/.md/.json` |
| `LongDocumentMeasure` (`.Summarize`, `.Translate`) | `Tests` | `KNOTE_LONGDOC_MEASURE_FILE`, opcionales `_CONTEXTS`, `_LENGTH`, `_LANGUAGE`, `_PAGES` | `longdoc-*.md` (junto al documento si falta la carpeta) |
| `PeriodSummaryMeasure.Summarize` | `Tests` | `KNOTE_PERIOD_MEASURE_DB`, `_PERIODS` (`aaaa-mm-dd..aaaa-mm-dd\|...`) o `_FROM`/`_TO`, opcionales `_KEYWORDS`, `_WORDS`, `_LANGUAGE`, `_ATTRIBUTES`, `_SEED` | `period-*.md`, `stage2-*.md/.html` (**escribe en la copia**) |
| `KnowledgeCardMeasure.WriteCards` | `Tests` | `KNOTE_KNOWLEDGE_MEASURE_DB`, `_CARDS` («Nombre» o «Nombre: Clase, Clase», separadas por `\|`), opcional `_LANGUAGE`; `KNOTE_RESOURCE_SMOKE_MODEL` (y el modelo de embeddings del repositorio en el mismo Ollama) | `knowledge-*.md` (**escribe en la copia**: las fichas, el catálogo y las clases; una ficha que ya existe se escribe otra vez con `Rewrite`) |
| `PeriodSummaryMeasure.History` | `Tests` | las mismas, sin IA y sin escribir; falla si Dapper y EF no coinciden | `history-selection-*.md` |
| `HistoryMeasure` | `Tests` | `KNOTE_HISTORY_MEASURE_DB`, opcionales `_NOTES` (250), `_SEED` (1) | `history-measure-*.md` |
| `JobsStateMeasure` | `Tests` | `KNOTE_JOBS_MEASURE_DB` | `jobs-measure-*.md` |

- `Tests/Helpers/MeasureSheet` genera las hojas HTML para valorar en el navegador (`Stage4Measure`, `PeriodSummaryMeasure`).
- `HistoryMeasure` **nunca toca las notas de la copia**: trabaja con copias suyas en una carpeta propia y al final las borra; sus filas
  quedan, sin copias.
- `JobsStateMeasure` solo escribe su clave (`JOBS/STATE:__Measure__`) y las filas de sus propios tipos, y las borra al terminar.

Ejemplo:

```powershell
$env:KNOTE_HISTORY_MEASURE_DB = "Server=.\sqlexpress;Database=KNoteTareasDB;Trusted_Connection=True;TrustServerCertificate=True"
$env:KNOTE_RESOURCE_MEASURE_FOLDER = "C:\Dev\KNote-Atlas\Medidas-Historial"
dotnet test KNoteTest.slnx --filter "FullyQualifiedName~HistoryMeasure"
```
