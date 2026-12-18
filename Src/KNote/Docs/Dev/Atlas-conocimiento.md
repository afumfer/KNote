# KNote Atlas: conocimiento (extracciones, fichas, candidatas y glosario que crece)

Especificación: `C:\Dev\KNote-Atlas\03-Etapa-5.md` (K1–K37). Lo común con los resúmenes (la cola, el ruido, la selección, `AiSummaryEngine`)
está en `Atlas-documentos-y-resumenes.md`.

**Cómo encaja todo.** Una **extracción** responde a una petición de una persona («la historia del QL») y queda como una nota. Una **ficha**
es una nota sobre un asunto que KNote escribe y mantiene al día. Las **candidatas** son asuntos que podrían tener ficha, y los **términos
propuestos**, los que las fichas encuentran para el glosario: las dos cosas esperan a que una persona decida.

**Lo que no se rompe:**

- **«People's notes» de una ficha es de las personas**: KNote la copia tal cual y nunca la cambia (solo le añade el porqué que una persona
  escribe al marcar una contradicción como revisada).
- **Una ficha editada a mano no se vuelve a escribir** salvo con «Rewrite», que lo pide una persona; el mantenimiento no la toca nunca.
- **Nada entra en el glosario sin que lo acepte una persona**, y lo que ya está en él no se cambia.
- **Extracciones y fichas solo salen de notas de personas**: son notas de KNote (`NoiseRules.KNoteNoteTypeNames`), no del sistema (se
  indexan y se citan), y ninguna tarea de la IA las lee como fuente. El catálogo sí es una nota del sistema.
- **Preparar y guardar no llevan IA** y están en `Service`; lo que llama al modelo está en `Ai/`. Entre las dos cosas pasan minutos: al
  guardar se comprueba otra vez todo lo que pudo cambiar.

## La extracción de conocimiento (5.1 y 5.2, K24–K32)

- Un tipo más del trabajo de los resúmenes (`EnumDocumentProcessKind.Extraction`, `DocumentProcessRequestDto.Extraction` con un
  `ExtractionRequestDto`): la misma cola, progreso, cancelación y rutas (`documents/estimate`, `documents`), sin rutas propias. La clave de
  la ejecución (`DocumentProcessRules.RunKey`) es la petición entera, con sus conceptos y las notas elegidas; `ExtractionError` la valida
  (de 3 a 2.000 caracteres; de 300 a 5.000 palabras, 1.500 de serie).
- **Conceptos** (`Ai/AiKnowledgeExtractor.PlanAsync`, tarea `PlanExtraction`, una llamada): de 1 a 6, cada uno con su nombre, de 1 a 3
  frases que se buscan por significado y hasta 5 palabras clave. La respuesta se lee con tolerancia (`Model/Core/ExtractionPlanRules`:
  líneas «Concept:/Search:/Keywords:», con números, negrita o viñetas, o un JSON); sin nada legible, un concepto con la petición entera. Los
  términos del glosario que nombra un concepto y sus variantes los añade KNote a sus palabras clave. **La estimación hace esta llamada y
  devuelve los conceptos** (`DocumentProcessEstimateDto.Extraction`, sin el texto de las notas): una ejecución pedida con ellos no vuelve a
  preguntar.
- **Fuentes, sin IA** (`PrepareExtractionAsync`, Staff; `Service/Core/KntExtractionSources`, reglas en `Model/Core/ExtractionSourceRules`):
  por concepto, por significado (desde 0,45, 30 notas, la mejor frase de cada nota) y por palabras (una búsqueda por palabra clave,
  ordenadas por cuántas coinciden y por fecha). **Por palabras** (6.2): la búsqueda de siempre (`KeywordSearch`: varias palabras, entre
  comillas, como frase), y de lo que encuentra se queda solo la nota que tiene la palabra clave **entera** (`HasTheWords`: también con la
  «s» o «es» del plural, sin mayúsculas ni acentos) en su título, etiquetas, texto, tareas o recursos: «Apolo» no es *apology* ni
  «dirigible», «redirigible». Se comprueban de la más reciente a la más antigua, por páginas de 50, hasta 30 de cada palabra: una palabra
  que tienen muchas notas no lee el repositorio entero. **La carpeta (con sus subcarpetas) y el periodo (fecha o historial, como la selección; solo
  «desde», hasta hoy) limitan solo la búsqueda.** Desde las 15 primeras de cada concepto, un nivel más sin límite de carpeta ni periodo:
  relaciones de las personas, sugeridas (`@Mentions`, `@Similar`) y citas del texto con la marca del repositorio. Puntuación: directa,
  la similitud (o 0,5 por palabras, +0,1 por las dos, +0,05 por otro concepto, hasta 0,15); un nivel más, la de la nota de origen por 0,6
  (relación o cita) o 0,5 (sugerida). Lo directo primero; la política de ruido y las relevancias deciden como en la selección; las notas
  de KNote nunca se leen (se cuentan). Como mucho 60 (`MaxSources`); «Review sources…» (5.2) elige las suyas (`SourceNoteIds`). Se leen la
  ruta, el texto limpio, **todas** las tareas, las descripciones de los recursos y hasta 2 fragmentos por nota (30 en total) de sus
  documentos más parecidos a las frases. Sin índice semántico, solo por palabras, y se dice por qué (`MeaningNotUsed`).
- **Lectura y redacción** (`Model/Core/ExtractionWritingRules`, tarea `ExtractKnowledge`): `AiSummaryEngine` lee las notas por lotes (piezas
  `#123` por carpeta y fecha) y une los apuntes si no caben; **una sola llamada final** escribe el cuerpo en su formato
  (`ExtractionDocument.FormatInstructions`) y, tras sus títulos fijos, «Key points», «Not found» y «Contradictions». `Split` los separa con
  tolerancia (títulos de cualquier nivel, en negrita o con dos puntos; sin títulos, todo es el cuerpo; «None.» o «Nothing.», vacío). Los
  conceptos cuya búsqueda no encontró notas los dice KNote («no note was found searching for it»), no la IA. El ritmo del modelo es el del
  resumen de un periodo (`PeriodSecondsPer1000Characters`).
- **Calidad de la redacción** (tras comparar qwen3.5:9b, gpt-6-luna y claude-haiku-5-5 con la misma petición):
  - el ejemplo de cita de todos los prompts es `#N` (`NoteCitationLinker.Example`), nunca un número: un modelo pequeño copiaba el `#123`
    del ejemplo y la nota 123 existía;
  - la llamada final pide la cita al final de la frase y prohíbe la nota como sujeto («#N says…», «According to #N…»), que Haiku usaba en
    cada frase;
  - contradicción es solo un mismo hecho con valores distintos (una fecha, una cifra, un nombre, un resultado), no un detalle que una
    nota da y otra no;
  - el plan pide palabras clave que distingan las notas del concepto (nombres, códigos, términos propios), nunca palabras generales
    («venta», «distribución») que encuentran notas de cualquier cosa.
  - (segunda ronda, con qwen3.6:35b) «Not found» sin citas, y el cuerpo solo con lo que dicen las notas: Luna escribía en el cuerpo una
    sección sobre lo que no se sabe y los dos modelos de pago citaban notas en «Not found»;
  - las citas pegadas (`#46#781`, la segunda no se enlazaba) se separan antes de partir la respuesta (`NoteCitationLinker.SeparateGlued`);
  - una llamada que falla por el servidor (un error de Ollama, un 5xx, la conexión cortada) se repite una vez a los 10 s
    (`AiResourceTask.AnswerAsync`, `IsTransient`, con aviso en el log), en todas las tareas: un Ollama que se cayó al cargar el modelo
    tiró una extracción de 26 minutos. Lo que falla por la petición (contexto, modelo que no existe, 4xx) no se repite.

  Lo demás depende del modelo: con Ollama ayuda subir su contexto (16K de serie; con 32K se hicieron menos de la mitad de llamadas) y, si
  no cabe en la GPU, su lote de lectura («Modelos locales grandes en Ollama» de `Pruebas-IA-y-medidas.md`), y
  Sonnet escribe mejor que Haiku. Con 60 fuentes, muchas de ellas números de revista de 10.000 a 16.000 palabras que solo mencionan el
  tema de pasada, los modelos locales se pierden: qwen3.6:35b atribuyó a notas nombres y datos que no estaban en ellas. Leer de las notas
  largas solo los pasajes del tema, como hacen ya las fichas (`KnowledgeReadingRules`), está pendiente.
- **La nota** (`SaveExtractionAsync`, Staff; `Model/Core/ExtractionDocument`): tipo `@KNoteExtraction` (nota de KNote, no del sistema: se
  indexa y se cita, pero no es fuente de resúmenes, sugeridas ni otras extracciones), en la carpeta pedida o, si es del sistema o ya no
  existe, en «KNote Summary». Tema, la petición en una línea. Texto: la cabecera oculta `<!-- knt-extraction {...} -->` (petición, formato,
  ámbito, idioma, modelo, fecha, conceptos, notas leídas con su huella y la huella del texto: `IsAsWritten`), los datos, el cuerpo, las
  tres partes y la tabla de fuentes con el motivo de cada una. Original de la IA adjunto; `@DerivedFrom` hacia cada nota leída, las citadas
  primero; las notas leídas no cambian. Cancelada o fallida, no se guarda nada.
- Tests: `Tests/ExtractionPlanRulesTests`, `ExtractionSourceRulesTests`, `ExtractionDocumentTests`, `ExtractionWritingRulesTests`,
  `ExtractionTextsTests`, `DocumentProcessRulesTests`, `ServiceTests/ExtractionServiceTests` (Dapper y EF), `AiKnowledgeExtractorTests` (un
  modelo falso), `InProcessIntegrationTests/SummaryInProcessTests`, y en `ClientWin.Tests`, `DocumentProcessingJobTests`. Smoke:
  `ExtractionSmokeTests` (`Pruebas-IA-y-medidas.md`).
- **La sección «Extract knowledge» (5.2a)**, la misma en las dos apps (`Model/Core/ExtractionSectionRules`: textos, la petición, la
  revisión): «Estimate» manda la petición **sin** conceptos ni notas elegidas (hace la llamada del plan y busca); «Review sources…» marca
  de entrada `Included` y devuelve `Chosen` (null si todas quedan como decide KNote; si no, las marcadas en el orden de las fuentes),
  **solo para esa extracción**, nunca como correcciones; «Extract» manda los conceptos de la estimación y la elección, si las hay (sin
  estimación también vale: la IA vuelve a planear). **Cambiar cualquier campo descarta la estimación y la elección.** Se recuerdan
  formato, palabras, idioma, modelo y las dos carpetas (`ExtractionParametersDto`), nunca la petición ni el periodo. La sección sigue la
  última extracción (`DocumentProcessRules.ForExtraction`). Tests: `Tests/ExtractionSectionRulesTests`.
- **«Saved extractions» y «Update» (5.2b, K31, K35)**:
  - **La lista no se guarda en ningún sitio**: `GetSavedExtractionsAsync` (Staff) busca las notas `@KNoteExtraction` con el filtro de notas
    y lee la cabecera de cada una (`SavedExtractionDto`: nota, cabecera, `IsAsWritten`), la más nueva primero. Sin cabecera (una persona
    la borró) sigue en la lista, sin «Update» (`CanUpdate`; la lista dice «header removed» y, seleccionada, `NoHeader`).
  - **«Update»** es una extracción más de la cola con `ExtractionRequestDto.UpdateNoteId`
    (`ExtractionSectionRules.UpdateRequest`): la petición, el formato, las palabras, las carpetas, el periodo, el idioma y **los conceptos
    de la cabecera** (sin plan; las guardadas antes de la 5.2b no los tienen y se vuelven a planear), con el modelo elegido en la sección;
    las notas se buscan otra vez. `UpdateNoteId` entra en la clave de la ejecución, y `AiKnowledgeExtractor.With` lo pasa al guardado
    (sin él, el test de la API vio que se guardaba como una extracción nueva).
  - **Antes de preguntar se estima** (`EstimateDocumentAsync` en la Web, `AiDocumentProcessor.EstimateAsync` en `ClientWin`): las notas
    se buscan otra vez sin la IA si la cabecera tiene conceptos (si no, la llamada del plan, cuyos conceptos pasan a la ejecución con
    `UpdateRequest(saved, alias, estimate)`: no se paga dos veces). `UpdateQuestion(saved, model, estimate)` dice lo que cambió
    (`ExtractionDocument.CompareSources`, solo las fuentes incluidas, la misma comparación que «Changes since»), las llamadas y el tiempo,
    y qué hará con la nota. Con `NothingChanged`, «Cancel» es el botón por defecto: Enter no gasta llamadas (motivo: el propietario
    preguntó si «Update» llamaba al modelo aunque nada hubiera cambiado; lo hace, la extracción entera, decenas de llamadas).
  - **Al guardar** (`SaveExtractionAsync`), `IsAsWritten` se comprueba **en ese momento**, no en la lista: si nadie cambió el texto, se
    reemplaza en **la misma nota** (su carpeta y su tema no cambian; el original adjunto, que se reconoce por su descripción
    `ExtractionDocument.IsOriginal`, y las relaciones `@DerivedFrom` se sustituyen; lo que añadió una persona se queda) y la versión
    anterior queda en el historial. Si una persona lo cambió, una **nota nueva** en la carpeta de la anterior, con «Update of #N…» en los
    datos y `@DerivedFrom` hacia ella (la última). Una nota que no es una extracción con cabecera: `KntSummaryTexts.NotAnExtraction`.
  - **«## Changes since yyyy-mm-dd»** (`ExtractionDocument.Changes`, sin IA) va tras los datos: las fuentes nuevas, las cambiadas y las
    que ya no se leen; o «No source changed». **Cambiada es la nota misma**: su huella (`PeriodNoteDto.SourceHash`: tema, texto, tareas y
    descripciones de sus recursos) se toma en `KntExtractionSources` **antes** de añadir los fragmentos de sus documentos, que dependen
    de los conceptos y del límite de 30: con ellos, una nota que nadie tocó salía cambiada (el dueño lo vio en sus pruebas). Cabecera
    versión 2; en la 1 la huella llevaba los fragmentos y se decide por la fecha de la nota. Sin conceptos en la cabecera, la IA los pide
    otra vez y salen otras notas: «Changes since» lo dice (`ConceptsAskedAgain`) para que no parezca que cambiaron las notas. Con los
    conceptos guardados, actualizar sin cambios da «No source changed» (`ExtractionServiceTests`).
  - El historial agrupa los cambios del mismo usuario y origen en 10 minutos (`HistoryRules.CanGroup`): una actualización justo después
    de extraer queda en la misma fila que la extracción, sin versión anterior propia, como cualquier cambio de esa sesión.

## La base de conocimiento (5.3 y 5.4, K1–K8, K14–K19, K36; `IKntService.Knowledge`, `KntKnowledgeCommands.cs`)

### Qué es una ficha

- **Una ficha es una nota de KNote** (`@KNoteKnowledge`, en `NoiseRules.KNoteNoteTypeNames`: no la lee ninguna tarea de la IA; no es del
  sistema), en la carpeta «KNote Knowledge Base», con dos atributos: **`Classes` (Tags Value)** y `State` (Active, Archived; vacío cuenta
  como Active). `Service/Core/KntKnowledgeNotes.EnsureAsync` crea el tipo, los atributos, la carpeta y `@DerivedFrom` la primera vez que
  se crea o escribe una ficha (con `KntAuthorizationBypass` y origen KNote); **leer no crea nada**.
- **Las clases** salen del apartado «Knowledge base classes» del perfil (`Model/Core/KnowledgeClasses.FromProfile`: una por línea o varias
  separadas por comas; sin mayúsculas ni acentos para compararlas; la forma del perfil gana). **KNote solo añade** a la lista del atributo
  (`AddClassesAsync`, anotado en el historial con origen KNote): al guardar el perfil (`KntNotesSaveAsyncCommand` →
  `AfterProfileSavedAsync`, solo si la base ya existe; un fallo solo va al log) y antes de crear o escribir una ficha. Quitar o renombrar
  una clase es cosa de una persona (en el perfil y en el editor de atributos); las fichas conservan la suya. Motivo de Tags Value y no texto
  libre: el filtro de notas encuentra una ficha por **una** de sus clases (ver «Filtro por atributos» en `Notas.md`).
- **Crear** (`CreateCardAsync`, ProjectManager, sin IA): nombre único entre las fichas (`KnowledgeRules.NameError`, sin mayúsculas, acentos
  ni espacios repetidos), sus clases (`AsInProfile`), Active, y las notas de las que partir que existan y no sean de KNote. Texto inicial
  `KnowledgeCard.New` y el catálogo escrito de nuevo.
- **El texto** (`Model/Core/KnowledgeCard`): cabecera oculta `<!-- knt-knowledge {...} -->` (nombre, notas de inicio, fuentes con su huella
  `ExtractionDocument.SourceHash`, `SystemHash`, modelo, fecha, idioma, contradicciones revisadas), un comentario de ayuda, la línea de
  datos y, con títulos en inglés, «Current state», «Facts» (cada hecho con `<!-- knt-fact id,id -->`, los ids de sus notas), «Timeline»,
  «Open questions», «Contradictions» (cada una con `<!-- knt-contradiction huella -->`, para «Mark as reviewed» de la 5.3b), «Related»
  (lo calcula KNote: otras fichas con 3 fuentes o más en común, `RelatedOf`) y **«People's notes»**, de las personas: KNote lo copia tal
  cual desde su título hasta el final, y la IA lo lee como datos (hasta 600 palabras).
- **Editada a mano** (`IsAsWritten`): la huella de la parte de KNote (sin la cabecera, hasta «People's notes»; saltos de línea y espacios de
  los extremos no cuentan) no coincide con `SystemHash`, o falta la cabecera. Entonces no se escribe otra vez salvo con `Rewrite`
  (`KnowledgeCardRequestDto.Rewrite`; la versión anterior queda en el historial). Escribir en «People's notes» no la marca. Archivada,
  nunca. Se comprueba al preparar **y otra vez al guardar**, con la nota leída lo último antes de escribirla
  (`KntKnowledgeSaveCardAsyncCommand`: lo que tarda va antes), para no pisar lo que una persona guarde mientras tanto.
- **Solo hay un título «## People's notes»**: si la IA lo escribe en su respuesta (recibe esa sección, y un modelo puede repetirla), `Split`
  descarta lo que va debajo y `Build` quita el título. Si no, la ficha parecía editada a mano y texto de la IA acababa en lo de las
  personas.

### Escribir una ficha

- **Escribir («Write now»)**: un tipo más del trabajo de los resúmenes (`EnumDocumentProcessKind.KnowledgeCard`, misma cola, rutas y
  progreso; `RunKey`: la ficha, `Rewrite` y el idioma). `PrepareCardAsync` (ProjectManager, sin IA) busca las fuentes como una extracción
  con **un concepto**: el nombre, sus variantes del glosario como palabras clave, y las notas de inicio (`EnumExtractionReason.Start`,
  puntuación 1,2, siempre incluidas); como mucho `MaxSources` de los ajustes (40). **Lo que lee una ficha está limitado**
  (`Model/Core/KnowledgeReadingRules`, con `cardTerms` en `KntExtractionSources.PrepareAsync`): las notas que solo entran por palabras van
  detrás de las demás; de cada nota, como mucho 12.000 caracteres (su comienzo y los párrafos que nombran el asunto o sus variantes, con
  «[…]» donde se quitó algo); y 300.000 en total (las que no caben quedan fuera, como las que pasan de `MaxSources`). La huella de la fuente
  se toma antes de recortar. Motivo, medido el 2026-12-13 en una copia de KNote05DB: «Sinclair QL» leía 40 notas, 25 de ellas artículos
  de 20.000 a 112.000 caracteres, 1,43 millones de caracteres en 38 llamadas (una hora con qwen3.6:35b-a3b, que no cabía en la VRAM), y
  entraban por «Sinclair QL» las historias de Motorola e Intel; con los límites, 316.000 caracteres en 9 llamadas. `Ai/AiKnowledgeWriter`
  lee por lotes con la tarea `WriteKnowledgeCard` («Knowledge base card», personalizable) y una llamada final escribe las cinco partes
  (`KnowledgeWritingRules.FinalRequest`, con las clases como contexto: «one of the Computers of the repository»); `Split` las separa con
  tolerancia. `SaveCardAsync` (ProjectManager): un hecho sin cita o con una nota no leída se quita, y los que pasan de `MaxFacts` (40)
  también (los dos se cuentan en los datos); las citas del final de los hechos, la cronología y las preguntas abiertas quedan entre
  paréntesis antes del punto (`KnowledgeCard.CitationsInBrackets`; las que son parte de la frase, «según #12», no); de la cronología solo
  quedan las líneas con fecha (`TimelineLines`: «1996-late» queda en 1996). Las tres cosas porque Haiku, en la medida del 2026-12-13, se
  pasaba de los hechos pedidos, citaba de dos formas distintas según la ficha y metía valoraciones sin fecha en la cronología; las
  instrucciones también lo piden, pero el guardado no depende del modelo. **El sitio de la respuesta**
  (`KnowledgeWritingRules.FinalOutputTokens`): 1.800 palabras además del estado actual (con 900, medido el 2026-12-16, una ficha de 40
  hechos y cronología larga se cortaba y perdía sin avisar lo que venía detrás), como mucho un tercio del contexto; la cronología se pide
  de 25 eventos como mucho. Y **los hechos se piden los últimos**, aunque en la ficha van los segundos: qwen3.5:9b escribió 77 donde se le
  pedían 40 y también se cortaba; así, lo que se corta son hechos que ya sobraban. Una ficha escrita sin hechos se anota en el log. Las
  citas de notas no leídas pierden el enlace; sustituye las `@DerivedFrom` (las relaciones de las personas, el tema, las clases y los
  ficheros se quedan), guarda con origen KNote, el ritmo del modelo y el catálogo.

### El catálogo y los ajustes

- **El catálogo** (`@KNoteKnowledgeCatalog`, nota del sistema y fuera del historial, en la carpeta de las fichas): `KnowledgeCatalog.Build`
  sin IA cada vez que se crea o escribe una ficha. Una tabla por clase (las del perfil primero, en su orden), una ficha en cada una de sus
  clases, «Without class» y «Archived» al final. Un fallo solo va al log.
- **Ajustes** (`AI/AI_KNOWLEDGE_SETTINGS`; leer Guest, guardar ProjectManager, anotado en el historial): idioma (vacío, el de la app),
  palabras del estado actual (300–1.500, 600) y notas que lee una ficha (5–40, 40).

### Al día sola: el trabajo y la puesta al día por partes

- **Qué es «desde la escritura»** (5.7): `KnowledgeCardHeaderDto.ReadDate` es el momento en que **se empezaron a leer** las notas y
  `Date`, el de guardar; entre los dos pasan minutos con un modelo local. Lo que se compara con las notas usa `ReadSince` (`ReadDate`, o
  `Date` en las fichas anteriores): lo que alguien cambia o crea mientras la ficha se escribe lo ve la siguiente puesta al día. Con `Date`
  se perdía para siempre. Por lo mismo, `PeopleNotesHash` es la huella de las «People's notes» **que leyó la IA**, no de las que hay al
  guardar.
- **El trabajo «Knowledge base»** (5.3b.1, K14, K16, K19; `Ai/Jobs/KnowledgeMaintenanceJob`, lo del `Service` en
  `Service/Jobs/KnowledgeMaintenance`, reglas en `Model/Core/KnowledgeMaintenanceRules`): mesa `Ai`, `Idle`, con testigo, apagado de serie,
  cada 30 min de 01:00 a 06:00, 3 fichas por ejecución, en los dos hosts, con el LLM recomendado. Pasa por tres comandos Staff que solo
  trabajan con el trabajo encendido y su testigo aquí (`KntKnowledgeCommandsCommon.CannotMaintainAsync`): `NextCardToMaintainAsync` y
  `PrepareCardToMaintainAsync`/`SaveCardFromMaintenanceAsync`, que heredan de los de «Write now» con otro rol y sin «Rewrite» (el
  mantenimiento nunca reescribe una ficha editada a mano). **Qué ficha toma** (`Ordered`: las nunca escritas primero, luego la escrita
  hace más tiempo; nunca una editada a mano ni archivada ni una ya tomada en la ejecución, `Skip`) y **por qué** (`Due`): nunca escrita;
  sin ninguna fuente (la archiva el propio comando, sin IA, con origen KNote, y rehace el catálogo); una fuente borrada; una fuente con
  otra huella (solo se calcula la de las que tienen filas en el historial desde la escritura o una fecha de modificación posterior,
  `Candidates`; `KntExtractionSources.HashAsync` la toma como al leerla: guardar sin cambiar nada no cuenta, una tarea sí); notas que
  añadió una persona y no ha leído (`NotesAdded`, 5.5c); «People's notes» con otra huella (`KnowledgeCardHeaderDto.PeopleNotesHash`, desde
  5.3b; las fichas de 5.3a no la tienen y no cuentan); y, solo si nada de eso y hay notas cambiadas desde la escritura que no leyó, la
  búsqueda de la ficha sin leer (`searchOnly`) y `NewNotes`: las que encuentra, no son ruido, no leyó y cambiaron desde entonces. Una
  ficha que falla se deja para la siguiente ejecución, **detrás de todas las demás** (`KnowledgeMaintenanceTakeDto.Last`; las recuerda el
  trabajo en memoria, hasta que se cierra la app): tres fichas sobre las que no habla ninguna nota ocupaban los tres sitios de cada
  ejecución y las otras no se escribían nunca. La línea: «2 cards written · 1 updated · 1 archived».
- **La puesta al día por partes** (5.3b.2, K17; `Service/Core/KntKnowledgeUpdate`, reglas en `Model/Core/KnowledgeUpdateRules`): una ficha
  escrita se pone al día por partes, con el trabajo o con «Write now» sin «Rewrite». `PrepareCardAsync` devuelve entonces
  `KnowledgeCardPreparedDto.Update` (`KnowledgeCardUpdateDto`) y en `Sources` solo las notas cambiadas (por su huella) y las nuevas del
  asunto (la búsqueda solo si cambiaron notas que no leyó, como `Next`). **Se escribe entera** (sin `Update`) si nunca se escribió, con
  «Rewrite», con más de la mitad de sus fuentes cambiadas o borradas (`WriteWhole`), si una nota que leer no cabe en lo que lee una ficha
  o si la ficha tal como está no cabe en la llamada final (`AiKnowledgeWriter` vuelve a prepararla con `KnowledgeCardRequestDto.Whole`,
  que, a diferencia de «Rewrite», no escribe una ficha editada a mano). **Si no cambió nada, no se escribe**: «Write now» devuelve el
  aviso `KntKnowledgeTexts.UpToDate` sin llamar a la IA; solo «Rewrite» la vuelve a escribir (con otro modelo o con reglas nuevas, por
  ejemplo). El mantenimiento ni siquiera la toma (`Next`). **Hechos**: los de notas sin cambios se quedan **tal cual** (la línea con su
  marca, sin la IA); los de una nota cambiada van a la IA para revisarlos; los de notas borradas salen, y uno con una borrada y otras solo
  pierde la cita y la marca de la borrada (`WithoutNotes`). **Contradicciones**: igual por sus citas (una con una nota borrada sale
  entera: falta un lado). La IA recibe la ficha tal como está, sin marcas (`KnowledgeWritingRules.UpdateRequest`: estado actual, hechos
  que se quedan y a revisar, cronología, preguntas abiertas, contradicciones que se quedan y a revisar, «People's notes») y las notas de
  las notas leídas (los lotes de siempre, `AiSummaryEngine` con `FinalExtraCharacters`: la ficha ocupa sitio en la llamada final); sin
  notas que leer (solo cambió «People's notes») es una sola llamada. Devuelve las cinco partes, pero de «Facts» y «Contradictions»
  `KnowledgeCard.Build` solo toma las que citan una nota leída ahora (las demás repiten lo que se queda) y las pone detrás de las que se
  quedan; pasado el máximo de 40, ceden su sitio las últimas de las que se quedan (al leer notas añadidas, no: 5.5c). La cabecera: las
  fuentes sin cambios como estaban y las leídas con su huella nueva. La línea de datos dice «N notes · brought up to date: M notes read».
  Medido con Haiku sobre una copia (2026-12-14, «Sinclair QL», 36 fuentes, una frase añadida al final de una nota de 26.000 caracteres): 2
  llamadas y 58 s en lugar de 5 y 112 s; 31 de sus 37 hechos quedaron exactos y la frase entró en los hechos y la cronología. Una ficha
  puesta al día puede pasar del máximo de fuentes (sus notas nuevas se añaden); «Rewrite» la vuelve a leer con el límite.
- **Leer la parte que cambió** (5.3b.2): de cada nota cambiada, su texto cuando se escribió la ficha sale del historial
  (`KntExtractionSources.TextAtAsync`, la copia de `HistoryRules.VersionAt`), y `KnowledgeReadingRules.Passages` lee, además de su
  comienzo y los párrafos que nombran el asunto, **los párrafos nuevos o cambiados** (comparados sin mayúsculas, acentos ni espacios),
  aunque no nombren el asunto. Salió de la medida de 5.3b.1: una frase añadida al final de una nota de 26.000 caracteres no se leía. Sin
  una versión exacta en el historial (una sesión de edición que empezó antes de escribir la ficha y siguió después) la nota se lee como
  siempre.

### Lo que revisa una persona

- **Contradicciones revisadas** (5.3b.2, K18; `MarkContradictionReviewedAsync`, ProjectManager): la huella va a
  `ReviewedContradictions` de la cabecera, que no es parte del texto de KNote (`SystemHash`): marcarla no cuenta como editar la ficha.
  Como la puesta al día por partes deja tal cual las contradicciones de notas sin cambios, una revisada sigue revisada; si cambia una de
  sus notas, la IA la vuelve a escribir y, con otro texto, otra huella: vuelve a «To review». `Build` deja en la cabecera solo las huellas
  revisadas que siguen en la ficha.
  - **En el texto de la ficha** (5.4b): una revisada lleva `*(reviewed)*` (`KnowledgeCard.ReviewedText`) antes de su marca. Lo escribe
    KNote, no la IA: `Build` lo pone a las revisadas que siguen y lo quita de las demás; no cuenta en la huella de la contradicción
    (`ContradictionHash`) y la IA no lo lee (`WithoutMarks`). Marcarla (`KnowledgeCard.MarkReviewed`) rehace `SystemHash` si la ficha
    estaba como la escribió KNote, y `KeptEditHash` si estaba mantenida como editada: no la convierte en editada a mano.
  - **El porqué** (opcional, `KnowledgeContradictionDto.Comment`, hasta 500 caracteres): una línea en «People's notes» que cita la
    contradicción (hasta 200 caracteres): «- Reviewed contradiction «…» (quién, fecha): comentario». Es texto de la persona, así que la IA
    lo lee la próxima vez que escribe la ficha; pero si «People's notes» estaba al día, `PeopleNotesHash` se rehace con la línea: el
    comentario solo no pone la ficha al día (cada marca costaría una puesta al día de la IA, que podría redactar otra vez la contradicción
    y devolverla a «To review»).
- **Archivar, mantener y reactivar** (5.3b.2, K19; ProjectManager): `ArchiveCardAsync` y `ReactivateCardAsync` cambian el atributo
  `State` (con el origen de quien lo pide) y rehacen el catálogo; `KeepCardAsync` pone `KeptDate` en la cabecera.
  `KnowledgeUpdateRules.ProposeArchive` propone archivar una ficha activa y escrita si lo más reciente de la última modificación de sus
  fuentes, su escritura y su `KeptDate` tiene 12 meses o más (contar la escritura evita proponer una ficha recién escrita de notas viejas).
- **«To review»** (5.3b.2; `GetCardsToReviewAsync`, Guest): por ficha activa, ordenadas por nombre: la marca de editada a mano (el
  mantenimiento ya no la escribe), cada contradicción sin revisar (con su texto, sus notas y la huella que pide «Mark as reviewed») y la
  propuesta de archivo con su fecha. Una ficha editada a mano que alguien mantuvo así no sale (ver «Keep as edited»).

### La sección en las dos apps

- **La sección «Knowledge base»** (5.4a; las dos apps, pestaña `atlas?tab=knowledge` en la Web, `RepositoryKnowledgeCtrl` en `ClientWin`):
  la lee cualquiera (`GetBaseAsync`, Guest: las fichas, las clases del perfil, los ajustes y la nota del catálogo, sin crear nada) y sus
  acciones son de ProjectManager (los comandos deciden; la Web avisa antes con `KntAccess`). Lo común está en
  `Model/Core/KnowledgeSectionRules`: las filas como el catálogo (`Rows`, una por clase de cada ficha, con `KnowledgeCatalog.Classes`), los
  textos, la línea del trabajo (de la fila de Scheduled del trabajo, `JobRow`/`JobLine`), las notas de inicio por número (`StartNotes`,
  que el comando de crear convierte en ids y rechaza si no existen o son de KNote) y la petición de la cola (`WriteRequest`).
  - **«Write now»/«Update now» y «Rewrite» estiman primero** (`documents/estimate`, `AiKnowledgeWriter.EstimateAsync`: prepara la ficha,
    sin la IA). Así, una ficha sin cambios da el aviso «is up to date» en la sección y no se encola (antes de esto, la ejecución acababa
    como fallida). Luego se pregunta con lo que costará (`WriteQuestion`, `SummaryTexts.CardEstimateLines`; «Rewrite» con Cancel por
    defecto) y se encola como una extracción (`ForCards`/`FindCard` la siguen). Una ficha archivada o editada a mano sin «Rewrite» se
    para antes de estimar (`WriteError`).
  - La lista se vuelve a leer al terminar una ejecución de una ficha, cuando cambia el trabajo «Knowledge base» (`JobChanged` en
    `ClientWin`, `KntJobWatch` en la Web) y cuando una de sus fichas se guarda o se borra en un editor (`EntitySaved`/`EntityDeleted` de
    `NoteExtendedDto` y `NoteDto` en `ClientWin`; `KntWindows.NoteSaved` en la Web). Los avisos no dicen el repositorio: la nota se busca
    entre las fichas de la sección. No hay columna de clases: la fila por clase ya las dice (en `ClientWin`, en el tooltip).
  - Rutas nuevas de `api/knowledge`: `GET base`, `POST cards/{id}/archive|reactivate|keep` y `contradictions/reviewed`
    (`ProjectManager, Admin`) y `GET review`; `IKnowledgeWebApiService` en la Web.
- **«To review» en la sección** (5.4b; K7, K18, K19): un bloque debajo de la lista, en las dos apps, con lo común en
  `Model/Core/KnowledgeReviewRules` (el resumen, las columnas Card / What / Detail, qué acciones tiene cada clase, sus preguntas y `Same`,
  que conserva la selección al volver a leer). Se lee con la lista; un fallo al leerlo solo se anota. Las acciones según la clase:
  contradicción, «Mark as reviewed» (un diálogo con el porqué: `KnowledgeReviewedForm`, `AtlasKnowledgeReviewedDialog`) y abrir sus notas
  (por número: `GetCitedNoteAsync` en `ClientWin`, `notes/number/{n}` en la Web, que no dan las notas del sistema); editada a mano,
  «Rewrite» (la de la lista, con Cancel por defecto) y «Keep as edited»; propuesta de archivo, «Archive» y «Keep» (las dos preguntan). En
  todas, «Open card».
  - **«Keep as edited»** (`KeepEditedCardAsync`, ProjectManager; `POST api/knowledge/cards/{id}/keep-edited`): guarda en la cabecera
    `KeptEditHash`, la huella del texto como lo dejó la persona (`KnowledgeCard.EditHash`). Mientras el texto no cambie
    (`IsEditKept`), la ficha no sale en «To review» y la lista la marca «Edited by hand (kept)»; sigue siendo editada a mano y el
    mantenimiento no la escribe. Si alguien la vuelve a editar, la huella ya no coincide y vuelve. `Build` no copia la huella: con
    «Rewrite» la ficha vuelve a ser de KNote. Una ficha sin escribir o como la escribió KNote da error (`KntKnowledgeTexts.NotEdited`).

## Las candidatas (5.5a y 5.5b, K9–K13)

- **Las candidatas** (5.5a, K9–K13; su pantalla, 5.5b, abajo): asuntos que podrían tener ficha. **No son notas**: la lista vive en
  `AI/AI_KNOWLEDGE_CANDIDATES` (`KnowledgeCandidatesDto`) y lo descartado en `AI/AI_KNOWLEDGE_DISMISSED` (1.000 como mucho, los más antiguos
  fuera); las dos protegidas, nunca anotadas. Todo lo que escribe en ellas es `Service/Core/KntKnowledgeCandidates`, con actualización
  condicional (`TryReplaceAsync`) y reintento: las escriben a la vez el trabajo y las personas.
  - **La detección** (`DetectAsync`, sin IA; reglas en `Model/Core/KnowledgeCandidateRules`) lee por páginas de 200 (`GetNoteTextsAsync`)
    las notas de las personas que deja pasar la política de ruido, sin guardar sus textos. Busca: **términos del glosario** en 8 notas y 2
    carpetas o más; **nombres repetidos** (`KnowledgeNameCounter`: de 1 a 3 palabras con mayúscula que no empiezan frase ni línea, sin
    palabras vacías, código ni direcciones) en 8 notas y 3 carpetas de segundo nivel o más, **y en el tema de 2 notas o más**; y **grupos de
    notas parecidas** (`GetLinkedPairsAsync`: las `@Similar` guardadas desde 0,75 y las relaciones de las personas, que pesan 1) de 5
    notas y 2 carpetas o más. Sin el tipo `@Similar` (el trabajo «Suggested relations» nunca corrió) no hay grupos.
  - **Tres reglas salieron de la medida** (copia de KNote05, 683 notas leídas en unos 3 s): sin la del tema, la lista se llenaba de «MHz»,
    «MB», «RAM» o «Estados Unidos»; los nombres son como mucho 15 de las 30 candidatas, porque desplazaban al glosario y a los grupos; y un
    grupo de más de 40 notas (las que lee una ficha) se parte pidiendo más parecido de 0,05 en 0,05, porque A~B~C encadena notas de asuntos
    distintos (salía uno de 82). No se ha medido en un repositorio grande. Medida: `Tests/ServiceTests/KnowledgeCandidateMeasure` (solo
    lee).
  - **Fuera** (`KnowledgeCandidateRules.Candidates`): lo que tiene ficha (su nombre, el de una variante del glosario, o la mitad de sus
    notas son fuentes de una), lo descartado (por nombre; un grupo, también por la mitad de sus notas) y lo ya propuesto. `KeepAsync` lee
    las fichas y los descartes al escribir, no al empezar: lo que una persona descarta durante la detección no vuelve.
  - **Aceptar** (`AcceptCandidateAsync`, ProjectManager) crea la ficha con `CreateCardAsync` y sus 20 primeras notas como notas de partida;
    con otro nombre, la candidata queda también como descartada, o volvería al día siguiente. Crear una ficha quita la candidata de su
    nombre. **Descartar** (`DismissCandidateAsync`, ProjectManager) escribe primero el descarte. **Proponer** (`ProposeCardAsync`, Staff; desde
    la 6.2, también el asistente, con `NoteIds`) añade una candidata desde una extracción guardada, con sus fuentes;
    las detecciones la conservan, y se puede proponer algo ya descartado.
  - El trabajo la hace al empezar, **una vez al día** (`DetectCandidatesAsync`, Staff, solo con el trabajo encendido y su testigo aquí). Si
    falla, solo se anota en el log y las fichas siguen; si una persona espera, se deja sin escribir nada y se repite en la siguiente
    ejecución.
- **Las candidatas en la sección** (5.5b; K12, K13): un bloque «Candidates» entre la lista de fichas y «To review», en las dos apps, con lo
  común en `Model/Core/KnowledgeCandidateSectionRules` (el resumen, «From», los ejemplos, la pregunta de descartar y `AcceptRequest`). Se
  leen con la lista; un fallo al leerlas solo se anota y deja las que había. Detectar no tiene botón ni ruta: «Run now» en «Background
  jobs» basta, y al acabar el trabajo se vuelve a leer (`JobChanged` en `ClientWin`; en la Web, `JobsHub.JobReceived`, porque `KntJobWatch`
  solo sigue las fichas que escribe una persona).
  - **«Accept…»** es el diálogo de «New card…» con la candidata (`KnowledgeNewCardForm`, `AtlasKnowledgeNewCardDialog`): el nombre escrito,
    y las notas de las que parte en una línea en lugar de su casilla. Si otra persona ya la decidió, se dice y se vuelve a leer.
    **«Dismiss»** pregunta con Cancel por defecto: en la pantalla no se deshace.
  - **«Propose as knowledge card…»** está en «Saved extractions» (`KnowledgeProposeForm`, `AtlasKnowledgeProposeDialog`) y solo pide el
    nombre: propone el primer concepto de la extracción, porque su tema suele ser la petición entera. Sin la cabecera no se puede.
  - Rutas: `GET api/knowledge/candidates` (cualquiera con sesión), `POST candidates/accept` y `candidates/dismiss` (`ProjectManager, Admin`;
    la clave en el cuerpo, como texto JSON) y `POST candidates/propose` (`Staff, ProjectManager, Admin`).

## Añadir notas a una ficha (5.5c)

- **«Add to a card…»** (5.5c; `AddNotesToCardAsync`, ProjectManager; reglas y textos en `Model/Core/KnowledgeAddRules`): las notas de una
  candidata o las que leyó una extracción guardada, añadidas a una ficha activa que ya existe. El texto de la extracción no se copia: una
  ficha solo sale de notas de personas.
  - Van en la cabecera oculta, que no cuenta en `SystemHash`: añadirlas **no es editar la ficha a mano**. `AddedNoteIds` son todas las
    añadidas, para siempre; `PendingNoteIds`, las que aún no ha leído. `StartNoteIds` no cambia. Lo elegido por personas es `Chosen` (las
    dos primeras), y la búsqueda de la ficha siempre parte de ellas.
  - **Límites** (`For`): solo las que la ficha no tiene, en su orden, 20 cada vez (`MaxPerAdd`) y 60 elegidas en total (`MaxCardNotes`). Las
    añadidas no gastan el máximo de los ajustes (`MaxSources`: el de los ajustes más ellas, 60 como mucho).
  - **No se escribe nada en ese momento.** «Update now» las lee por partes (`KntKnowledgeUpdate`: como las nuevas del asunto) y el trabajo
    toma la ficha por `NotesAdded`. Al guardar salen de `PendingNoteIds` las que tenía la ficha **al prepararla**, aunque alguna quedara
    fuera por los límites (o la tocaría siempre); las añadidas mientras se escribía esperan a la siguiente. Una ficha editada a mano las
    admite, pero solo «Rewrite» las lee, y el diálogo lo dice.
  - **Hechos** (`KnowledgeAddRules.MaxFacts`): una ficha con notas añadidas tiene hasta 60 (`MaxCardFacts`), no 40, también al escribirla
    entera; el máximo se pide al modelo, se le deja sitio en la respuesta (`FinalWords`) y sale en los datos. Y al leer notas añadidas
    (`KnowledgeCardUpdateDto.Added`) **los hechos que se quedan no ceden su sitio a los nuevos**: si no caben, sobran los últimos de los
    nuevos. Medido con qwen3.5:9b en una copia («Sinclair QL», 29 hechos, 20 notas añadidas): con 40 y la regla de siempre, el modelo
    devolvió 29 nuevos y solo quedaron 11 de los que tenía; ahora, de 39 quedan los 39 y entran 21 de los 56 nuevos. En una ficha que ya
    tiene 60 los nuevos no entran hasta «Rewrite» (medido: 0 de 9 con otras 20 notas).
  - La candidata queda decidida (descartada, para que no vuelva), también si la ficha ya tenía todas sus notas; la extracción no cambia.
  - Pantallas: `KnowledgeAddToCardForm` y `AtlasKnowledgeAddDialog`, desde «Candidates» y «Saved extractions», con la ficha más parecida ya
    elegida (`ProposedCard`) y lo que va a pasar (`Preview`). Ruta: `POST api/knowledge/cards/add-notes` (`ProjectManager, Admin`).
  - **Aviso de ficha parecida** (`SimilarText`) mientras se escribe el nombre en «New card…», «Accept…» y «Propose as knowledge card…»: el
    mismo nombre, uno dentro del otro como palabras enteras, o una ficha que ya lee la mitad de las notas. Solo avisa.

## El glosario que crece (5.6, K21–K23)

- **El glosario que crece** (5.6, K21–K23; reglas en `Model/Core/GlossaryProposalRules`, `Service/Core/KntGlossaryProposals`, comandos en
  `KntAtlasContextCommands`): **nada entra en el glosario sin que lo acepte una persona**.
  - **De dónde salen**: la llamada final de una ficha pide, además de sus partes, `## Glossary terms` («término | significado |
    otras formas | (#12)»; se piden 8 y se guardan 5 nuevos: un modelo pequeño repite algunos que ya se le dijeron). No es parte de la
    ficha (`KnowledgeCardSaveDto.GlossaryTerms`) ni cuesta otra llamada; no se pide si no hay notas que leer.
    `KnowledgeCardPreparedDto.KnownTerms` le dice los que no repetir: los del glosario, los que esperan y los descartados que salen en sus
    notas. Las extracciones no proponen.
  - **El filtro no depende del modelo** (`Read`): un término se queda si tiene significado, si **lo escribe, como palabra entera, una de las
    notas leídas que cita** y si no está en el glosario (ni como variante) ni descartado; una variante, si la escribe alguna nota leída.
  - **Dónde esperan**: `AI/AI_GLOSSARY_PROPOSALS` (`GlossaryProposalsDto`: los que esperan, 50 como mucho, y los descartados), protegida y
    nunca anotada. Se escribe con `KntAiValues.UpdateAsync` (condicional, común con las candidatas). El mismo término de otra ficha solo
    junta sus notas. Lo que ya está en el glosario desaparece de la lista al leerla. Un fallo al proponer solo va al log: la ficha ya está
    guardada.
  - **Otro nombre de una ficha**: `KnowledgeAddNotesDto.ProposeVariant`, al añadir una candidata a una ficha, propone su nombre como
    variante (`VariantOf`) del de la ficha. Una persona puede proponer lo que se descartó.
  - **Aceptar** (ProjectManager, con cambios o sin ellos) guarda la nota del glosario como cambio de quien acepta: `GlossaryTable.Append`
    añade una fila tras la última de la primera tabla, y `AddVariant` una variante en la celda de su término (si no está, crea su fila y
    `NeedsMeaning` pide el significado). **Nunca cambia un término ni un significado que ya están.** Un glosario en HTML no se toca: se
    dice. Aceptado con otro término, el propuesto queda descartado.
  - Rutas: `GET api/atlas/glossary/proposals` (cualquiera con sesión) y `POST …/accept` y `…/dismiss` (`ProjectManager, Admin`).
  - **Pantallas** (5.6b; textos y comprobaciones comunes en `Model/Core/GlossaryProposalSectionRules`): en `ClientWin`, la pestaña «Proposed
    terms (N)» de `AtlasForm` (`GlossaryProposalsPanel`, y `GlossaryTermForm` para «Edit…»), con la lógica en `AtlasCtrl`; en la Web,
    `AtlasGlossaryProposals` bajo el glosario y `AtlasGlossaryTermDialog`. Ni «Accept» ni «Dismiss» preguntan: lo hecho se dice bajo la
    lista y queda seleccionado el término que ocupa su sitio (`Next`), para recorrerla seguida. «Accept» de un nombre sin su término en el
    glosario (`NeedsMeaning`) abre «Edit…». Tras cada decisión se vuelve a leer todo: cambian el glosario y lo que recibe la IA.
  - **La casilla** de «Add to a card…» (`KnowledgeAddRules.VariantText`): solo con una candidata, si su nombre no es el de la ficha y los
    dos pueden ser un término; apagada de serie.

## En el `Server`

- Extracciones guardadas: `GET api/summaries/extractions` (Staff+); su «Update» va por `documents` con `UpdateNoteId`.
- Base de conocimiento (`KnowledgeController`, `api/knowledge`): `GET settings` y `GET cards`, cualquier usuario con sesión; `PUT settings`
  y `POST cards` (crear), `ProjectManager, Admin`. Escribir una ficha va por `documents` con `Kind` `KnowledgeCard`: el comando es de
  ProjectManager y, con `EnforceAuthorization`, un Staff recibe un error.

## En la Web

- **Extract knowledge** (`AtlasExtraction`, pestaña `extraction`, Staff+; `AtlasReviewSourcesDialog` en `KntDialogFrame`, que cierra con
  `Accepted(Chosen)`): «Estimate» con su `CancellationTokenSource` (la cancela «Cancel» o el cambio de un campo; la petición se corta en el
  `Server`, que para la llamada del plan); «Extract» con `KntSingleFlight`; el progreso con `KntJobWatch`. La petición se lee con `oninput`
  (los botones siguen lo escrito). Campos recordados en `localStorage` (`KNoteExtraction:{RepositoryId}:{usuario}`), las carpetas solo si
  siguen existiendo. Sin rutas nuevas: `EstimateDocumentAsync`/`SummarizeDocumentAsync` con `Kind = Extraction`. «Saved extractions»: la
  lista (`GET api/summaries/extractions`, Staff+) se lee al abrir, con «Refresh» y cuando una ejecución de la sección acaba con su nota
  (una vez por ejecución); «Open» (también doble clic) y «Update» (`EstimateDocumentAsync` con `checkingUpdate`, que deshabilita Estimate
  y Extract y dice `CheckingUpdate`; después `dialogService.Confirm` con la pregunta en párrafos y `AutoFocusFirstElement = false` si nada
  cambió, y `SummarizeDocumentAsync`), también en el clic derecho.

## En ClientWin

- **Extract knowledge** (`AtlasCtrl.ExtractionCtrl` = `RepositoryExtractionCtrl`, incluido, `Views/RepositoryExtractionForm` en código;
  `IsAvailable` por `KntSummaryPrepareExtractionAsyncCommand`, Staff): «Estimate» llama a `AiDocumentProcessor.EstimateAsync` con un cliente
  del modelo (`CreateChatClient`) y su propio `CancellationTokenSource`; un cambio de campo sube `_version` y deja atrás la estimación en
  curso; mientras estima, la barra de progreso se mueve sin fin, y la estimación que descarta un campo deja dicho cuál
  (`DiscardedText`: un aviso de «estimación perdida» no se pudo explicar sin él). «Review sources…» abre `ReviewSourcesCtrl` (incluido,
  modal, `Views/ReviewSourcesForm` en código: casillas, #, tema, carpeta, concepto y motivo). «Extract» por
  `Store.DocumentProcessing.Start`; la sección sigue `FindExtraction` (`ExtractionRun`). Campos recordados en
  `AppUserState.Session.Extractions` por repositorio y usuario, escritos con `SaveSettings` al estimar, extraer, cambiar de repositorio o
  cerrar. «Saved extractions»: `LoadSavedAsync` al cargar el repositorio, con «Refresh» y cuando la ejecución de la sección acaba con su
  nota (`_listedAfterRun`, una vez por ejecución), conservando la seleccionada (`SelectedSaved`, que escribe la vista); la lista
  (`KntListView`) se rehace solo si cambia. «Update» (`UpdateSavedAsync`) estima (`IsCheckingUpdate`, con la barra de espera), pregunta
  con `Confirm` (`KntMessageBox` con `MessageBoxDefaultButton.Button2` si nada cambió) y arranca con `Store.DocumentProcessing.Start`;
  «Open» abre la nota en su editor. `ChooseFolder` (recibe la carpeta actual), `RunReview`, `ChooseModel`, `CreateChatClient`, `Confirm` y
  `SaveSettings` son `internal`. Tests: `RepositoryExtractionCtrlTests`, `ConfigSerializationTests`.
