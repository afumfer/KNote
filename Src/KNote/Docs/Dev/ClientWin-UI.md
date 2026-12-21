# La UI de `ClientWin` (WinForms)

Detalle de `ClientWin/CLAUDE.md`: el porqué de sus reglas de UI y los «dónde». Lo de cada funcionalidad está en su documento, en las
secciones «En ClientWin».

## Escalado (DPI)

- **`SystemAware`** (`ApplicationHighDpiMode` en el csproj): la app se maqueta una vez a la escala del sistema y Windows la reescala al
  cambiar de monitor. Se probó **`PerMonitorV2`** y descuadra las vistas embebidas (`TopLevel = false`) al pasar a un monitor de menor
  escala: no lo actives sin rehacerlas.
- El diseñador trabaja a 100 % (`ForceDesignerDPIUnaware`), así que todos los formularios tienen `AutoScaleDimensions = 7x15`.
- **Lo que tiene que caber en otro control** no se dimensiona con `LogicalToDeviceUnits`: el formulario se escala por su fuente, que no es
  exactamente esa escala (a 200 %, unos 1,86 frente a 2). Mídelo sobre el contenedor ya escalado: su `ClientSize` y el margen de un control
  del Designer. Pasaba con el valor de `NoteAttributeEditorForm`, que tapaba la flecha del combo. Lo que se crea en código (las filas de
  `ReadVarForm`) se coloca midiendo, cuando la ventana ya tiene su escala.
- **Alineaciones**:
  - una etiqueta sobre una caja, una lista o un combo se alinea con `ControlLayout.AlignTextTo` (su texto con el del control; GDI deja un
    margen antes del texto);
  - un botón pegado a la derecha de una caja (`...`, `X`) se iguala a ella con `ControlLayout.AlignToTextBox` tras
    `InitializeComponent()`, porque el alto real de una `TextBox` lo decide su fuente;
  - ancho y separación de ese botón: `ControlLayout.SideButtonWidth` (27) y `SideButtonGap` (5), en píxeles lógicos. En el Designer se
    escriben esos valores y en código se pasan por `LogicalToDeviceUnits`. En una pareja `X` + `...` la separación se aplica a los dos;
  - un texto de estado que puede no caber, junto a otros controles: `Utils/SingleLineLabel`. Un `Label` con `AutoEllipsis` parte el texto largo
    y, si sus líneas no caben, pinta la primera más arriba que sus vecinos (pasaba en «Suggested by KNote» de `NoteEditorForm`);
  - una fila de botones a la derecha junto a una etiqueta: el panel no puede ser más estrecho que la fila. `Panel1MinSize` del
    `SplitContainer`, en código, porque el del Designer no se escala (`KNoteAIAssistantForm.AlignPromptHeader`).
- **`Anchor = Right` en `NoteEditorForm` no es fiable**: una etiqueta `AutoSize` anclada a la derecha acabó sobre otro botón en el equipo del
  propietario y nunca en un harness. Se coloca desde el botón vecino, en código.
- **`Utils/WindowPlacement.EnsureVisible`** al restaurar una posición: puede caer fuera de todas las pantallas, incluso en el hueco entre dos
  monitores.
- **`Utils/KntContextMenuStrip`**: el `ContextMenuStrip` de WinForms calcula sus márgenes a 96 PPP y solo los reescala en `PerMonitorV2`; a
  200 % la barra lateral quedaba más estrecha que la casilla del check. Al añadir uno en el diseñador, cambia su tipo.
- **Barras de herramientas** con su `Padding` y `RenderMode` por defecto (`ManagerRenderMode`, con `KntToolStripRenderer`): un `Padding`
  vertical extra no las hace más altas, aplasta sus botones.
- **`Views/FooterButtons`**: 75 × 29, como los del Designer, escalados con el formulario, y más anchos solo si el texto no cabe (`FitTexts`
  en `OnLoad`, que mide el texto inicial: crea los botones con el texto más largo). **Sin `AutoSize`**: se medía a la escala de Windows y el
  formulario lo volvía a escalar (a 200 %, 96 de alto en lugar de 62).
- **Un texto traducido puede no caber donde cabía el inglés** (`Utils/TextsLayout`): después de `ApplyTexts`, `FitWindow(this, paneles...)`
  mueve la columna de campos que una etiqueta taparía, ensancha los botones y, con ellos, la ventana (sus paneles y pestañas tienen que estar
  anclados a la derecha); `Fit(panel)` hace lo mismo sin tocar la ventana (paneles embebidos) y `FitButtons` va antes de colocar en código unos
  botones. `FitWindowHeight` da a un texto de varias líneas el alto que necesita. Además, `Fit` centra cada etiqueta en el campo de una
  línea que acompaña (`CenterOnField`): la altura real del campo no es la del diseñador. Los campos que deban llenar el ancho, anclados a los dos lados. En inglés solo centra las etiquetas. Un formulario nuevo del diseñador lo llama igual; compruébalo con el harness en los 14 idiomas.
- **Las columnas de un `ListView` no se escalan solas**: `LogicalToDeviceUnits(ancho)` al crearlas, o `ListViewColumnResizer.FitToContent`.
- **Una sección embebida construida en código no se escala sola**: su formulario nunca carga y `AtlasForm` ya se escaló antes de
  recibirla. Sus tamaños y márgenes pasan por `LogicalToDeviceUnits` (`RepositoryExtractionForm.Px`/`Pad`), también los de
  `FooterButtons`. No vale envolverla en `SuspendLayout`/`ResumeLayout`: el autoescalado no ensancha los controles de un
  `TableLayoutPanel`, y los combos acababan con 43 píxeles. Sin escalar, a 200 % los botones de 29 píxeles cortaban su texto.

## Iconos

- `KntIcon` + `SetKntIcon(...)`/`KntIconProvider` (ver `KntIcons/CLAUDE.md`).
- Icono de la app: `Resources/Icons/KNote.ico`, expuesto por `Utils/AppIcon`. `KntForm` lo pone en `OnLoad` (`WindowIcon`, que una vista
  sobrescribe si su ventana es otra cosa, como `AppInfoAlarmsForm`). Asignarlo en el diseñador dejaría una copia del `.ico` en cada `.resx`.
- La marca de check de los menús la dibuja `Utils/KntToolStripRenderer` con `KntIcon.Check` (fijado en `AppTheme.Apply`): la de WinForms se
  copia sin escalar y sale recortada. Los menús sin imágenes dejan `ImageScalingSize` en 16x16: con él se dimensiona el hueco del check.

## Modo oscuro (`Utils/AppTheme`, `General.ColorMode`)

- Lo pinta WinForms (`Application.SetColorMode`), pero solo en las ventanas creadas después: cambiarlo con ventanas abiertas las deja a
  medio pintar. Por eso se aplica una vez en `Program.Main` y cambiarlo pide reiniciar (`Store.RestartRequested`).
- Lo que WinForms no resuelve se adapta en un único punto:
  - iconos (`KntIcons`);
  - `ListViewStyle`;
  - `DataGridViewStyle`;
  - el visor Markdown (`KNoteWebViewStyle.css` con `prefers-color-scheme`, que `KntEditView` fija según el modo).
- **`KntForm.OnLoad` → `AppTheme.AdjustControlsForDarkMode`** corrige:
  - el borde `Fixed3D`, que en oscuro sale como un marco blanco grueso;
  - `TabPage.UseVisualStyleBackColor = true`, que también sale como marco blanco;
  - el combo `DropDownList` con `FlatStyle.Standard`, que pasa a `Flat` y se invalida en `SizeChanged`. Si no, un combo anclado dejaba la
    flecha vieja a media caja. El que ya es `Flat` en el Designer se invalida igual (el modelo de «Period summary» se quedaba con dos
    flechas); el enganche se pone una sola vez aunque la llamada se repita.
- **`AtlasForm` vuelve a pintarlo todo (`Invalidate(true)`) al acabar un cambio de tamaño** (`OnResizeEnd`, y al maximizar o restaurar):
  sus secciones son muchas ventanas hijas, un cambio de tamaño solo repinta la parte nueva de cada una y, en oscuro, lo que se movía
  (flechas, barras de scroll, texto que vuelve a partirse) quedaba como huellas de otro color al soltar el ratón. Pasaba **solo en un
  monitor de escala distinta a la del sistema** (externo a 100 % con el principal a 200 %): con `SystemAware`, Windows reduce la imagen de
  la ventana y durante el arrastre reduce también los fotogramas a medio pintar. Mientras se arrastra puede quedar algún resto; quitarlo del
  todo pide `PerMonitorV2` (ver arriba). Cambiar `Size` por código no
  lo reproduce; el bucle de redimensionado de Windows (`WM_SYSCOMMAND SC_SIZE` y flechas, en un programa de pruebas) reprodujo la flecha
  doble.

  Los controles añadidos después del `Load` (los paneles de `PanelView()` en `KNoteManagementForm.LinkComponents`) necesitan otra llamada.
  Un TextBox de una línea que pasa a `FixedSingle` se encoge 1 px arriba y abajo, y lo siguen los botones de `AlignToTextBox`.
- `Utils/FlushTabControl`: para un `TabControl` cuyo contenido llega al borde con su propia barra de scroll; en oscuro el margen interior se
  ve como un hueco.
- Un `ListView` desactivado se pinta en oscuro blanco y sin elementos: se deja activo y se ignora la acción (las sesiones del asistente
  mientras responde).
- Los informes y su previsualización se quedan siempre en claro: son para imprimir.

## HTML, WebView2 y diagramas

- `Service.Notes.UtilMarkdownToHtml` ya devuelve el HTML saneado (las vistas WebView2 de `NoteEditorForm`/`PostItEditorForm` y los
  informes).
- El editor HTML (`HtmlEditorControl`, motor de IE en modo IE7, sin `rgba()`: por eso el saneador escribe `#rrggbb`) recibe
  `Service.Notes.UtilSanitizeHtml(...)`.
- Las vistas no ejecutan scripts: `KntEditView.ContentScriptsEnabled = false`, solo para el HTML de `ShowNavigationContent`; una URL
  navegada sí los ejecuta.
- El chat de IA (`AiChatHtml`) y el chat room (`ChatRoomHtml`) tienen su propia página con scripts y escapan el HTML.
- **Mermaid** (`KntEditView.RenderDiagrams`, en las vistas de la nota, de su tarea y del post-it):
  - solo si el HTML tiene `class="mermaid"`, esa navegación activa los scripts;
  - la página (`KntEditViewControl/KntDiagrams.Page`) lleva la CSP `script-src https://knote.diagrams/` y termina con `mermaid.min.js` y
    `kntMermaid.js` (`data-knt-render`), servidos desde el host virtual `knote.diagrams` (`KntEditView.DiagramsScriptsFolder` =
    `Resources\mermaid`, fijado en `Program.cs`);
  - **descartado**: dejar los scripts apagados e inyectar Mermaid con `ExecuteScriptAsync`. Su DOMPurify usa Trusted Types, cuyo callback
    Chromium no ejecuta en una página sin scripts.
- **Citas `#123`**:
  - `NoteCitationLinker.LinkForDesktop` (enlaces `knt-note:123`) en las vistas de la nota, de sus tareas, del post-it y del asistente;
  - `KntEditView.LinkHandler` gestiona la navegación;
  - `Core/NoteCitations` abre el editor fuera del callback de WebView2.
- **Nada modal tras un `await` de WebView2** (`PrintToPdfAsync`, `EnsureCoreWebView2Async`…): la continuación corre en línea dentro de la
  devolución de llamada. Un `MessageBox` ahí abre un bucle anidado que WebView2 no admite y el proceso muere sin excepción .NET (fail-fast
  `0x80000003` en `EmbeddedBrowserWebView.dll`). `await LeaveWebView2CallbackAsync()` (un `Task.Yield()`) lo encola en el contexto de
  WinForms.
- **WebView2 se queda el foco** al cargar una página y las teclas pulsadas ahí no llegan a los atajos de los menús de WinForms. La página
  reenvía los atajos con `postMessage` y el host los lanza con `BeginInvoke`, fuera del callback; tras cada carga, el foco vuelve a la caja
  de texto (asistente de IA). Reutiliza ese patrón en otra vista WebView2 con atajos.

## Informes (`KNote.Reports` + `ClientWin/Core/Reports`)

- HTML + CSS en una ventana con WebView2, desde la que se imprime (diálogo de Chromium) o se guarda como PDF (`PrintToPdfAsync`). No hay GDI+
  ni librerías de PDF.
- **Comunes con la Web** (proyecto `Reports/`): `ReportDocument`, `ReportHtml` y sus CSS (`EmbeddedResource` con `LogicalName`),
  `NotesListReport`, `NoteDetailReport`/`NoteDetailReportData`, `NotesBook`, `NotesListCsv`, `NotesListSnapshot`, `NotesListContext`,
  `HygieneReport`, `ReportFileName`, `TraceNoteRows`. En `ClientWin/Core/Reports` solo quedan `ClientWinReportResources` (recursos por el host virtual) y
  `PdfNamedDestinations`.
- **La lista «tal como se ve»**: el orden, las columnas visibles y el filtro en memoria solo existen en la vista, así que
  `NotesSelectorForm` los entrega como `NotesListSnapshot` (`INotesListSnapshotProvider`). El origen es `NotesListContext`
  (`KNoteManagementCtrl.GetNotesListContextAsync`).
- `ReportPreviewCtrl.ShowAsync(Store, service, buildReport, resourcesRootPath)` comprueba el rol (Staff) **antes** de construir el informe.
  El CSV es su propio caso de uso, `NotesListCsvExportCtrl`.
- Particularidades de `ReportPreviewForm` (no las deshagas):
  - **`DefaultBackgroundColor` blanco**: el motor de impresión pinta con ese color los márgenes del PDF. El gris de la previsualización lo
    pone el CSS (`@media screen`).
  - **HTML servido desde memoria** (`WebResourceRequested` sobre `https://knote.report/`), no `NavigateToString`, que tiene un límite de
    2 MB. Sin scripts de página; los enlaces solo se abren fuera si son http, https o mailto; los de una nota (`knt-note:N`), en su editor.
  - **Números de página de un índice**: Chromium no soporta `target-counter()`. Un informe con `ResolvePageReferences` se pagina en dos
    pasadas:
    1. Se imprime a un PDF en memoria (`PrintToPdfStreamAsync`).
    2. `PdfNamedDestinations` lee en qué página quedó cada destino.
    3. `ReportHtml.FillPageReferences` rellena los marcadores, que tienen ancho fijo para no cambiar la paginación.

## Listas, pestañas y esperas

- **`Utils/KntListView`**: WinForms falla (`ListViewSubItemCollection[-1]` en el hit test de accesibilidad de `WmMouseDown`) si la lista se
  rellena mientras se pulsa. `KntListView` solo traga ese error, ya tratado el clic.
- `ListViewColumnResizer.FitToContent`: las columnas a la medida de sus textos, cada una como mucho el 30 % y la principal el resto. No
  encogen mientras la ventana está abierta.
- **`AutoGenerateColumns = false` después de configurar las columnas** de un `DataGridView`: si no, el grid las regenera y mueve los índices
  (le pasaba a «Similarity» y «Fragment»).
- **Pestañas con `SelectedIndex`**: si los menús llamaban también a `SelectTab`, la lista se cargaba dos veces, con dos búsquedas a la vez
  (`tabExplorers`).
- **`Core/WaitCursor` cuenta los vivos**: el árbol (`async void`) acababa después que `OnInitialized` y, al restaurar «el valor anterior»,
  dejaba el cursor de espera para siempre.
- **`Views/WorkProgressForm`** (`IViewKNoteManagement.ShowWorkInProgress`): una ventana sobre la principal, si dura más de 400 ms, con
  «Cancel». La usan la búsqueda y el filtro de la pestaña *Search/Filter*. Cancelado, la lista se queda como estaba (`LastLoadCanceled`); el
  repositorio no se para, solo no se usa.

## Maquetado en código

- Ventanas y secciones hechas en código: `BackgroundJobsForm`, `JobSettingsForm`, `NoteVersionForm`, `RepositoryChangesForm`, el `History`
  de `NoteEditorForm`… El ejemplo completo es `RepositoryPeriodSummaryForm.LayoutSections`, que se ejecuta en cada refresco y al cambiar de
  tamaño.
  - Cada parte mide lo que su texto; las vacías u ocultas no dejan hueco.
  - **Lo que se ve lo decide el estado del `Ctrl`, no `Visible`**: `Visible` es `false` mientras la sección no está en pantalla.
  - Una fila a la derecha de un panel con scroll no va anclada. Se coloca en el ancho útil (`ClientSize`) y se recoloca con
    `ClientSizeChanged`, porque la barra de scroll cambia el ancho sin que salte `Resize`. Si al colocarla cambia el ancho, se repite.
    Anclada, «Generate» quedaba en parte bajo la barra.
- **`ListBox` dibujado a mano** para una lista de secciones (`AtlasForm`): un `TabControl` vertical gira el texto.
- `Utils/ToolStripItemToolTip`: el tooltip de un elemento de la barra de estado, encima. El de la propia barra salía bajo el cursor y, abajo
  de la pantalla, parpadeaba.

## Harness: medir o capturar ventanas sin la app

- Un WinExe de pruebas que referencie `ClientWin.csproj` abre formularios reales:
  - `new Store(new FactoryViewsWinForms())` y `ctrl.Run()`;
  - `PrintWindow(..., PW_RENDERFULLCONTENT)` incluye WebView2;
  - `Application.SetDefaultFont` simula el 125 % o el 150 %.
- **Termina con `Environment.Exit`**: `Store.SaveConfig()` escribe siempre en `%LocalAppData%\KNote`, y cerrar la ventana como un usuario
  sobrescribiría la configuración real.
- Si la app está abierta, `bin\Debug` está bloqueado: compila con `-p:OutDir=<carpeta>`. No filtres la salida con un `grep` que también
  encuentre «error» en una cadena `&&`.
