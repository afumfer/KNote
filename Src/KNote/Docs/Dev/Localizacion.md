# Idiomas de la interfaz (localización)

La interfaz de las dos apps y los mensajes que llegan a la persona, en su idioma, con la infraestructura de .NET: `.resx`, ensamblados
satélite y `ResourceManager`, por `CultureInfo.CurrentUICulture`. El plan por fases y las decisiones están fuera del repositorio, en
`C:\Dev\KNote-Int`. Un texto que falta en una traducción se muestra en inglés (el neutro).

## Idiomas

- `Model/Core/KntLanguages`: inglés, el **neutro** (el texto de cada `XxxTexts.resx`), y los de los satélites de .NET: `cs, de, es, fr,
  it, ja, ko, pl, pt-BR, ru, tr, zh-Hans, zh-Hant`, cada uno con su nombre en su idioma. **La misma lista** en `Directory.Build.props`
  (`SatelliteResourceLanguages`, más `pt`, en el que Radzen trae sus textos): deja fuera los satélites de los paquetes en otros idiomas.
  Un test lo comprueba.
- **Qué idioma se muestra** (`KntLanguages.Resolve`): el elegido, si KNote lo tiene; si no, el del sistema (en la Web, el del navegador),
  por su cultura o sus padres (`es-MX` → `es`, `zh-CN` → `zh-Hans`, `zh-HK` → `zh-Hant`), o si no otro del mismo idioma (`pt-PT` →
  `pt-BR`); si no, inglés.
- **Solo el idioma**: la elección cambia `CurrentUICulture`. Los formatos (fechas, números, separador del CSV, `CurrentCulture`) siguen la
  configuración regional del sistema o del navegador.

## Cómo se elige y se aplica

- **`KntLanguages.Apply(elegido)`**, una vez, al arrancar cada app y antes de mostrar nada: fija `DefaultThreadCurrentUICulture` (también
  los hilos del pool, donde corren los trabajos) y `CurrentUICulture`. `SystemUICulture` es el del sistema (o del navegador) tal como
  arrancó el proceso. **Cambiar de idioma exige reiniciar** (las listas estáticas de textos se calculan una vez).
- **ClientWin**: `GeneralConfig.UiLanguage` en `KNoteData.config` (vacío: el del sistema). `Program.Main` lo lee con
  `AppConfigStorage.ReadUiLanguage` **antes del splash**, sin cargar la configuración. Se elige en Opciones › Global options; al cambiarlo,
  `KNoteManagementCtrl.Options` ofrece reiniciar (como el modo de color).
- **Web**: la cookie `KNoteLanguage` (`KntLanguages.CookieName`; sin ella, el del navegador), con `js/knt-language.js`. `Program.cs` la
  aplica antes de `RunAsync` y pone `<html lang>`. Se elige en el panel de Apariencia (`KntThemeSelector`), que vuelve a abrir la app.
  `BlazorWebAssemblyLoadAllGlobalizationData`: el idioma puede no ser el del navegador. Los satélites de la cultura elegida se cargan
  aunque el navegador esté en otro idioma (comprobado).
- **Server** (`Helpers/KntLanguage`): el suyo, `Localization:DefaultLanguage` o el del sistema (en KNote Local, el del usuario), para lo
  que hace solo (trabajos programados, correos). El de **cada petición**, con `UseRequestLocalization` y un proveedor propio: la cookie y,
  sin ella, el primer idioma de `Accept-Language` (`KntLanguage.Of`, con `KntLanguages.Resolve`); antes de la autenticación, y responde
  `Content-Language`. Los formatos siguen siendo los del servidor (la única cultura admitida); los informes ponen los del usuario con
  `?culture=` (`ReportsController.UseCulture`, solo `CurrentCulture`). **Los hubs**: `KntHubLanguageFilter` pone en cada llamada el de la
  petición que abrió la conexión (la cookie llega también en ella).
- **Trabajos** (`KntJobEngine`): cada uno corre con el idioma de quien lo pidió (el del hilo al encolarlo); los programados, con el del
  proceso.
- Los tests que llaman a un `Server` externo (`WebApiTestBase`) piden inglés (`Accept-Language: en`).

## Dónde van los textos

- **En `Resources\XxxTexts.resx` de cada proyecto** (el nombre termina en `Texts`): el neutro en inglés y sus traducciones al lado
  (`XxxTexts.es.resx`). `Directory.Build.targets` hace que **la propia compilación** escriba su clase (`$(RootNamespace).Resources.XxxTexts`,
  pública, una propiedad por texto, en `obj`): no hay `Designer.cs` ni herramienta personalizada de Visual Studio, es igual con
  `dotnet build` y VS Code, y un texto que no existe no compila. Las traducciones no siguen el patrón: solo son satélites.
- **Un `.resx` por área, no por clase**. `Model/Resources/KntTexts.resx`: lo que comparten las dos apps (enumerados, roles, estados,
  validaciones de los DTO); cada proyecto, los suyos: `ServiceTexts`, `AiTexts`, `ServerTexts`, `ReportTexts`,
  `WebTexts` y `RadzenTexts` (Client), `WinTexts` (ClientWin), `HtmlEditorTexts`, `EditViewTexts`, `LauncherTexts`. Los repositorios
  usan `KntTexts`.
- **Claves semánticas** (`Area_Que`, p. ej. `Language_System`), con un `comment` que diga dónde sale y qué es cada `{n}`.
- **Parámetros con formato compuesto** (`string.Format(XxxTexts.Clave, a, b)`), nunca frases a trozos ni concatenadas: cada idioma
  ordena la frase a su manera. Singular y plural, dos claves.
- **Un texto traducido no es una constante**: nada compara mensajes para decidir. Para saber qué falló, un código, no su texto:
  `Result.AddError(KntErrorCodes.X, mensaje)` y `HasError(KntErrorCodes.X)`; `AddErrors(otro)` copia los mensajes y los códigos de otro
  `Result` (también por JSON: `ErrorCodes`).
- **Ni `const` ni `static readonly`** en `Model`, `Service`, `Ai`, `Reports` y `Server`: el `Server` atiende cada petición en su
  idioma, así que un texto se lee cada vez (`static string X => XxxTexts.Clave;`). Una lista de textos (`KntConst.AlarmType`…), una
  propiedad que la construye cada vez. En `Client` y `ClientWin` sí valen (`KntSections`, `KntThemes`): cambiar de idioma reinicia la app.
- **Validaciones de los DTO**: `[KntRequired]` (`Model/Core`, un `RequiredAttribute` con su mensaje en `KntTexts`), o
  `ErrorMessageResourceType` en los demás atributos; nunca `ErrorMessage = "..."`.
- **Textos que se juntan** (`" · {0} failed"`): sus espacios de los extremos son los mismos en todas las traducciones (lo comprueba
  el test). Un salto de línea dentro de un `<value>` se escribe `&#xA;`: con `core.autocrlf` git lo dejaría en CR LF.
- **Al añadir o cambiar un texto, cambian el neutro y todas sus traducciones** en el mismo commit.
- **Informes** (`Reports`, `ReportTexts`): el HTML lleva `<html lang>` del idioma de la interfaz y el pie «Page {0} of {1}» se pasa a
  CSS con sus contadores (`ReportHtml.PageOfPages`). Las columnas de `NotesGridColumns` se construyen en cada llamada (el `Server`
  atiende cada petición en su idioma). El `lang` de un libro (`NotesBook`) es el de su contenido.
- **Textos de Radzen** (paginador, filtros de las listas, diálogos, calendario…): Radzen trae los suyos en `de, es, fr, it, ja, pt`. Para
  los demás idiomas, `Client/Resources/RadzenTexts.resx` (las claves y el inglés de Radzen, `RadzenStrings`, solo las de los componentes
  que usa la Web) con sus traducciones **solo** a `cs, ko, pl, ru, tr, zh-Hans, zh-Hant`, y `Helpers/RadzenTextsLocalizer`
  (`Radzen.ILocalizer`, registrado tras `AddRadzenComponents`): responde con la traducción de la cultura o de sus padres, y `null` en
  cualquier otro caso (Radzen pone el suyo). Un componente de Radzen nuevo en la Web: sus claves en `RadzenTexts`. Las etiquetas ARIA
  que Radzen junta con espacios (`DataGrid_FilterOperatorAriaLabel`…) se quedan en inglés.
- **Las traducciones** a los idiomas que no son el español se hicieron a máquina (fase 6 del plan): conviene que las revise quien hable
  cada idioma. Términos de KNote que se mantienen: KNote, KNote Atlas, los roles, «People's notes».

## En cada app

- **ClientWin, textos del diseñador**: cada formulario con textos tiene su `Form.Texts.cs` (anidado con `DependentUpon`) con
  `ApplyTexts()`, que pone los de `WinTexts` y se llama **justo después de `InitializeComponent()`**. El diseñador conserva el inglés.
  Claves `{Clase}_{Miembro}` (+`_ToolTipText`, `_PlaceholderText`, `_ToolTip`; el título, `{Clase}_Text`). **Un texto nuevo o cambiado en
  el diseñador** va también a `ApplyTexts` y a `WinTexts` (con sus traducciones): `ClientWin.Tests/FormTextsTests` falla si no dicen lo
  mismo (con una lista corta de textos que no se traducen: KNote, Markdown…). Los espacios del final (relleno junto a un icono) se
  conservan. Igual en `HtmlEditorControl` (`HtmlEditorTexts`).
- **ClientWin, textos del código** (mensajes, columnas de las listas, menús que se construyen): `WinTexts`. **Los literales que son
  nombres no se traducen**: `DisplayMember`, `ValueMember`, `DataPropertyName`, el `Name` de una columna, la carpeta `Resources`.
- **Web**: `WebTexts` en las páginas y componentes (`@WebTexts.Clave`), y en los `XxxWebApiService` (el título del aviso de un error).
  `[Required]` con `ErrorMessageResourceType = typeof(WebTexts)`. Una frase con un valor en negrita, `KntMarkup.Format/Bold` (todo
  codificado salvo el `<b>`). Los textos de `index.html` antes de que arranque la app («Loading...», el error y «Reload») los traduce
  `js/knt-language.js` con su tabla de los 14 idiomas: un idioma nuevo va también ahí. `manifest.webmanifest` y `<title>`, sin traducir.
- **Launcher** (`LauncherTexts`): en el idioma del sistema, sin ajuste propio; sus logs, en inglés. **KntEditViewControl**: `EditViewTexts`.
- **Herramientas** de la migración (fuera del repositorio, en `C:\Dev\KNote-Int\tools`): `KntRes.cs` (añadir, quitar, listar lo que
  falta y traducir con un TSV), `KntLit.cs` (literales del código) y `KntWinForms.cs` (los `Form.Texts.cs`). Útiles para un idioma
  nuevo: `kntres untranslated <cultura>` da los textos sin traducir y `kntres translate` los aplica.

## Qué se queda en inglés

- Todo lo que va o viene del LLM: prompts, descripciones y resultados de las herramientas (`KNote.Ai`, `AiPromptComposer`). Sí se traduce
  lo de la IA que ve la persona (tarjetas de acción, estados, avisos).
- Logs, mensajes técnicos y `KLogs.RegistryMessage` (se guarda en la BD; lo ya guardado queda en el idioma en que se escribió).
  También las excepciones (`ArgumentException`, `KntRepositoryException` «KNote repository error…»), las etiquetas de
  `KntTimings.Measure`, los motivos de `KntAuthorizationBypass` y el `ToString()` de los parámetros.
- Lo que KNote **guarda como dato o contenido de una nota**: los títulos y descripciones de las notas, tipos y atributos del sistema, los
  `EntityTitle` del historial de la estructura (`KntHistory.*Title`), los textos de las notas de KNote (resúmenes, extracciones,
  `SearchEvaluationReport`), los valores tabulados (`Add`/`Replace`) y `Status`. Los roles son nombres propios.
- Lo que se guarda en el idioma del momento: el resultado de un trabajo en su historial y el texto de una tarjeta de acción del asistente.
- KntScript (el lenguaje) y su biblioteca, KntLab, KntRedmineApi. La ventana de la consola de KntScript sí se traduce, como lo que ella
  escribe en su salida.
- Los **formatos de «Extract knowledge»** en la nota y en la tarjeta del asistente (`ExtractionDocument.FormatName`); las pantallas usan
  `KntConst.ExtractionFormat`.
- **Descripciones de los tipos del sistema** (`SystemTypes`): se ven en el idioma de la interfaz (`Description`), pero la base de datos guarda
  la inglesa (`StoredDescription`): un repositorio lo abren personas con idiomas distintos.
- **Marcadores que el código busca**: `KnowledgeCard.PeopleNotesHeading`, los nombres `@` de `SystemTypes`, `KntConst.SystemFolderNames` y
  las etiquetas del sistema.

## Tests

- `Tests` y `ClientWin.Tests` fijan `CurrentUICulture` en `en` en su `[AssemblyInitialize]` (`TestAssemblySetup`): comparan los textos
  con los ingleses, también en una máquina en otro idioma. Los formatos siguen siendo los de la máquina.
- `Tests/ResourceTextsTests` lee los `Resources\*Texts*.resx` de **todas** las fuentes (`Client` y `ClientWin` incluidos): cada traducción
  tiene las claves del neutro, ninguna vacía, con los mismos `{n}` y los mismos espacios en los extremos, y es de un idioma de
  `KntLanguages`; y las de `Model`, `Service`, `Ai` y `Server` se leen de sus ensamblados satélite. Un `{n}` de más o una llave fuera de
  sitio solo fallarían al mostrarse.
- `Tests/KntLanguagesTests`: la resolución del idioma y que `Directory.Build.props` conserve todos los satélites.
- `ClientWin.Tests/FormTextsTests`: los textos del diseñador de `ClientWin` y `HtmlEditorControl` y los de su `ApplyTexts` (ver «En cada
  app»).
- `ResourceTextsTests` lee los satélites de `Tests/bin`: tras cambiar un `.resx`, compila `KNoteTest.slnx` (compilar solo `KNote.slnx`
  deja viejos los de los tests).
- **Un idioma nuevo**: en `KntLanguages`, `Directory.Build.props`, `js/knt-language.js` y, si Radzen no lo trae, `RadzenTexts`.
