# Manual KNote

## Introducción

KNote es un gestor de notas y tareas minimalista. Las tareas o notas se almacenan en bases de datos y se pueden organizar en carpetas temáticas. Estas notas pueden contener diferentes recursos (imágenes, archivos adjuntos, ...), vincular diversas alarmas y enriquecerse con atributos personalizados. KNote integra también un lenguaje minimalista con el que puedes automatizar tareas. Además de gestor de tareas puedes darle otros usos a KNote, por ejemplo un pequeño gestor de contenido. 

Se soportan dos motores diferentes de bases de datos, Sqlite para tareas personales y SQL server para uso corporativo. 

KNote tiene también dos front-end diferentes, una aplicación windows de escritorio a la vieja escuela (WinForm app) y un aplicativo Web (Blazor app).


## Guía de usuario

### Ficheros de configuración (aplicación de escritorio)

La aplicación de escritorio de Windows guarda su configuración en la carpeta `%LocalAppData%\KNote`, en dos ficheros XML:

| Fichero | Qué contiene | Cuándo cambia |
|---|---|---|
| `KNoteData.config` | Lo que tú configuras: el idioma de la interfaz, cómo entras, repositorios (sus nombres se guardan en sus bases de datos, ver *Repositorios*), proveedores de IA, cuenta de correo (SMTP), opciones de alarmas y autoguardado, chat room (su servidor y tu token de acceso) y ajustes de ServerCOM. | Solo cuando cambias un ajuste. |
| `KNoteState.config` | Lo que KNote recuerda por sí mismo: último usuario con el que entraste (nunca la contraseña), última carpeta activa, posición y tamaño de las ventanas, disposición de las listas, paneles visibles, las filas del panel de alarmas, y el último proveedor de IA y las opciones de vista del asistente de IA. | Mientras usas la aplicación. |

Borrar `KNoteState.config` solo restablece la disposición de las ventanas. Borrar `KNoteData.config` hace que KNote arranque como si fuera la primera vez: tus bases de datos no se borran, pero se pierde la lista de repositorios y de proveedores de IA.

**Contraseñas y API keys.** La contraseña de la cuenta de correo, las API keys de los proveedores de IA (también la clave de búsqueda web de Ollama), el token de acceso del chat room y la contraseña incluida en la cadena de conexión de un repositorio (autenticación SQL) se guardan cifradas con la protección de datos de Windows, ligadas a tu usuario de Windows y a este equipo. Las cadenas de conexión sin contraseña (SQLite, autenticación de Windows) siguen siendo legibles. Si copias `KNoteData.config` a otro equipo o usuario, esos secretos no se pueden descifrar: KNote te indica al arrancar cuáles debes volver a introducir, y el resto se carga con normalidad. Un secreto escrito en texto plano a mano en el fichero se acepta y se cifra la siguiente vez que se guarde.

**Copias de seguridad.** Cada vez que se guarda un fichero, la versión anterior se conserva a su lado como `KNoteData.config.bak` / `KNoteState.config.bak`. Si un fichero no se puede leer, KNote carga su `.bak` y te avisa.

**Actualización desde una versión anterior.** Las versiones anteriores guardaban todo en un único `KNoteData.config`. La primera vez que arranca esta versión, convierte ese fichero automáticamente en los dos anteriores, conservando todos tus valores (las contraseñas y API keys se conservan, ahora cifradas). Se guarda una copia del fichero antiguo, **sin** contraseñas ni API keys, como `KNoteData.config.v1.bak`.

**Volver a una versión anterior.** Las versiones anteriores no pueden leer los ficheros nuevos y fallarán al arrancar. Para volver: cierra KNote, guarda en otro sitio una copia del `KNoteData.config` actual, renombra `KNoteData.config.v1.bak` a `KNoteData.config`, borra `KNoteState.config`, arranca la versión anterior y vuelve a introducir tus contraseñas y API keys.

### Idioma de la interfaz

KNote muestra sus menús, ventanas y mensajes en alemán, checo, chino (simplificado y tradicional), coreano, español, francés, inglés, italiano, japonés, polaco, portugués (Brasil), ruso y turco. Por defecto usa el idioma del sistema (en la aplicación Web, el del navegador); si KNote no lo tiene, otra variante del mismo idioma (el portugués de Portugal muestra el de Brasil) o, si no, el inglés. Solo cambia el idioma: las fechas, los números y el separador de los ficheros CSV siguen la configuración regional de Windows o del navegador.

- **Aplicación de escritorio**: **Tools > Options ...** (Herramientas > Opciones), pestaña **Global options**, **Language** (idioma). *System language* sigue a Windows. KNote ofrece reiniciar para aplicarlo. Se guarda en `KNoteData.config`.
- **Aplicación Web**: el panel **Appearance** (el botón de la paleta de la barra superior), **Language**. *System language* sigue al navegador. La app vuelve a abrirse en el idioma elegido. El navegador lo recuerda (en una cookie), así que cada navegador conserva el suyo; el servidor también escribe en él los mensajes y los informes que te prepara.
- **El lanzador de KNote Local** sigue el idioma de Windows.

Lo que KNote envía a la IA y lo que recibe de ella va en inglés, igual que los registros (logs). Los textos que KNote escribe en las notas (resúmenes, extracciones, fichas de conocimiento) se quedan en el idioma en que se escribieron. Este manual cita las opciones por su nombre en inglés: con la interfaz en español aparecen traducidas. Las traducciones a los idiomas que no son el inglés ni el español se hicieron a máquina y pueden tener errores.

### Acceso, usuarios y roles (aplicación de escritorio)

**Cómo entras.** Por defecto la aplicación de escritorio te identifica con tu **cuenta de Windows**, sin pedirte nada (como la seguridad integrada de SQL Server). En **Options → Sign in** puedes elegir en su lugar **With a KNote user name and password**; el cambio se aplica la próxima vez que arranque KNote (te ofrece reiniciar). A partir de entonces, KNote pide un usuario y una contraseña al arrancar, proponiendo el último usuario usado. La ventana de acceso tiene también un enlace **Use my Windows account instead**, que entra con la cuenta de Windows y vuelve a dejar la opción como estaba.

**Cada repositorio tiene sus propios usuarios.** Al arrancar KNote, y siempre que vinculas o creas un repositorio, se comprueba tu usuario en ese repositorio:

| Situación | Qué pasa |
|---|---|
| Estás registrado en él | El repositorio se vincula. Con un usuario de KNote, la contraseña también tiene que coincidir. |
| No estás registrado en él | La ventana **Register user** te pide el nombre completo y el correo (y una contraseña). Si entras con un usuario de KNote, la contraseña es la del acceso, para que las mismas credenciales abran todos tus repositorios. |
| Contraseña incorrecta, usuario deshabilitado o registro cancelado | El repositorio no está disponible en esta sesión. Se mantiene en tu configuración y se vuelve a intentar en el siguiente arranque; KNote te dice el motivo al abrirse la ventana principal. |

Si ninguno de tus repositorios te acepta, KNote te deja reintentar (volviendo a pedir el usuario, si entras con uno de KNote) o cerrar.

**Roles.** Tu rol es por repositorio, así que puedes ser Admin de tu repositorio personal y Guest en uno compartido. Los roles son jerárquicos: cada uno puede hacer todo lo de los anteriores, y algo más.

| Rol | Qué añade |
|---|---|
| **Guest** | Navegar por carpetas y notas, buscar y filtrar, abrir notas para leerlas, vincular y desvincular repositorios, ayuda y "acerca de". |
| **Staff** | Crear, editar y borrar notas (y sus tareas, recursos, alarmas y notas trazadas), post-its, mover notas y cambiar etiquetas, imprimir y exportar a CSV, alarmas de información de la aplicación, opciones, proveedores de IA, chat y asistente de IA. |
| **Project manager** | Crear, editar y borrar carpetas, consola de KntScript y ejecutar el código de las notas, asistentes de KNote del catálogo. |
| **Admin** | Administrar el repositorio (usuarios, tipos de nota, atributos, tipos de traza), crear repositorios, servidor de puerto COM y herramientas del laboratorio. |

Las opciones que no pertenecen a un repositorio (opciones, IA, chat, scripts, crear un repositorio...) usan tu rol más alto entre tus repositorios.

**Quién recibe qué rol.** El primer usuario que se registra en un repositorio donde `adminKNote` sigue siendo el único Admin pasa a ser Admin también: quien crea un repositorio nuevo lo administra. A partir de ahí, los usuarios nuevos se registran como **Guest** hasta que un Admin les sube el rol en **Repository → Users**.

**Dónde se ve.** La barra de estado de la ventana de gestión muestra tu usuario, tu rol en el repositorio activo (cambia al pasar a una carpeta de otro repositorio) y tu rol de aplicación, p. ej. `jdoe · Personal repository: Admin · Application: Admin`. Su tooltip, encima de la barra de estado, muestra cómo has entrado y tu rol en cada repositorio vinculado; un doble clic abre **My profile**.

**Tu perfil y tu contraseña.** **Tools → User** tiene dos opciones, para cualquier rol:

- **My profile ...**: tu nombre completo y tu correo, tal como están en el repositorio activo. Solo un Admin puede cambiar tu nombre de usuario. Cambiar el correo pide tu contraseña actual. **Save it in every linked repository** (marcada por defecto; aparece cuando hay más de uno) los guarda en todos tus repositorios.
- **Change password ...**: tu contraseña actual y la nueva, dos veces. Cambia en todos los repositorios vinculados, porque cada uno guarda tu usuario (si entras con un usuario de KNote, la misma contraseña tiene que abrirlos todos). Si un repositorio la rechaza (otra contraseña allí, un usuario deshabilitado...), los demás cambian igualmente y KNote te dice cuál; si entras con un usuario de KNote, ese repositorio no se abrirá en tu próxima sesión hasta que tenga la misma contraseña.

Una contraseña nueva tiene al menos 8 caracteres y no puede ser tu nombre de usuario, también al registrarte o cuando la pone un Admin; las contraseñas puestas antes siguen valiendo.

**¿Olvidaste tu contraseña?** El enlace **Forgot your password?** de la ventana de acceso explica quién puede ponerte una nueva, ya que tu usuario está en cada repositorio y la aplicación de escritorio no tiene un correo desde el que enviar un enlace: un Admin de cada repositorio (**File → Repositories → Edit repository properties → Users**, editar el usuario, **Reset password**); el **Forgot your password?** de la aplicación Web, si el repositorio también lo usa la Web; o tu cuenta de Windows, si tus repositorios tienen ese usuario.

**Cuando una opción no es para tu rol.** Todos los menús siguen disponibles; elegir uno que tu rol no permite solo te indica qué rol hace falta. Una nota abierta por un Guest se abre para leerla: KNote lo avisa y los cambios no se pueden guardar. Los procesos automáticos (reabrir post-its, alarmas, alarmas de script) se saltan los repositorios donde tu rol no los permite.

**Actualización desde una versión anterior.** La primera vez que se abre una base de datos con esta versión se actualiza automáticamente: el rol *Public* pasa a llamarse **Guest** (así que los usuarios registrados como *Public* solo pueden leer hasta que un Admin los sube a Staff), la errata *ProjecManager* pasa a **ProjectManager** y el usuario de ejemplo `owner` se borra si nunca se usó. Las versiones anteriores no conocen los nombres nuevos de los roles; guarda una copia de una base de datos compartida antes de abrirla con esta versión.

Estos permisos los aplica la aplicación. Quien se conecte a la base de datos directamente, con su cadena de conexión, no queda limitado por ellos: protege también las bases de datos compartidas con los permisos de la propia base de datos.

### Repositorios (aplicación de escritorio)

Un repositorio es una base de datos de KNote, SQLite o SQL Server. El menú **Repository** vincula uno existente, crea uno nuevo o edita las propiedades del seleccionado. Su pestaña **General** pide, en este orden, el tipo de base de datos, dónde está (directorio y fichero en SQLite; servidor\instancia y base de datos en SQL Server), el contenedor de recursos (su nombre, si se guarda una copia de cada recurso en la base de datos, su carpeta raíz y su URL raíz) y el **Name** (nombre) del repositorio.

**Valores por defecto.** **Create new repository** se abre con todo relleno, así que basta con darle un **Name** (nombre):

- **SQLite**: la base de datos en `%LocalAppData%\KNote\Data` y los recursos en una carpeta propia dentro de `%LocalAppData%\KNote\Resources`, las dos con el nombre del repositorio (*Mi trabajo* da `Mi_trabajo.db` y `Mi_trabajo`). Cambian con el nombre hasta que escribas otra cosa en ellas, y KNote nunca propone un fichero que ya existe ni una carpeta que ya tiene algo dentro.
- **SQL Server**: el servidor de otro repositorio que tengas vinculado, si lo hay, y la base de datos `KNote_` seguida del nombre. KNote crea la base de datos si no existe, así que tu cuenta de Windows necesita permiso para crear bases de datos en ese servidor. **Save a copy of the resource content in database** (guardar una copia del contenido de los recursos en la base de datos) sale marcada, porque los demás usuarios de la base de datos pueden no llegar a tu carpeta; en SQLite sale sin marcar.
- Las carpetas que propone KNote se crean al aceptar. Una que escribas tú tiene que existir ya.

Al vincular un repositorio existente, KNote solo propone el nombre del contenedor de recursos: lo demás es donde ya está ese repositorio.

**La URL raíz de los recursos** es la dirección que usan las notas para sus imágenes y ficheros. Déjala vacía y KNote la calcula a partir de la carpeta raíz: `D:\Notas\Mis recursos` da `file:///D:/Notas/Mis%20recursos`. Si cambias la carpeta, la URL cambia con ella, salvo que hayas escrito otra (por ejemplo, la dirección de un servidor Web que publica esa misma carpeta), que se conserva tal cual.

**El nombre se guarda en la base de datos.** El nombre que ves en el árbol de carpetas, la barra de estado y los títulos de las ventanas se guarda en la propia base de datos del repositorio, así que todo el que la abre, en la aplicación de escritorio o en la Web, ve el mismo nombre. Lo das al crear el repositorio, y un Admin del repositorio puede cambiarlo en **Edit repository properties**. No puede ser el nombre de otro repositorio que tengas vinculado. Al vincular un repositorio existente no se pide el nombre: es el de su base de datos.

**Un vínculo por base de datos.** Cada base de datos recibe además un identificador propio al crearse. Una base de datos ya vinculada no se puede volver a vincular, ni tampoco una copia suya (copiar una base de datos copia también su identificador): KNote te dice qué repositorio es. Si dos repositorios de tu configuración resultan ser la misma base de datos, solo se abre el primero, y KNote te avisa al arrancar.

**Ficheros SQLite.** KNote abre las bases de datos SQLite en modo WAL, para que varios usuarios de la aplicación Web, o varias ventanas, puedan guardar a la vez. Junto al fichero de la base de datos (p. ej. `knote.db`) verás otros dos mientras está en uso, `knote.db-wal` y `knote.db-shm`: son parte de la base de datos, no los borres. Para copiar la base de datos (una copia de seguridad, otro equipo), cierra antes KNote y el servidor Web, así todo queda en el fichero `.db`. Guarda las bases de datos SQLite en un disco del equipo que las usa, no en una carpeta de red.

**Actualización desde una versión anterior.** Las versiones anteriores guardaban el nombre del repositorio (su *alias*) en `KNoteData.config`. La primera vez que esta versión abre un repositorio, su base de datos toma ese alias como nombre (o, si no lo hay, el nombre de la base de datos: el fichero SQLite o la base de datos de SQL Server), y el alias se quita del fichero. Un repositorio que no se puede abrir conserva su alias hasta que se pueda. Si otro usuario ya abrió una base de datos compartida con esta versión, ves el nombre que le dio su alias; un Admin puede cambiarlo.

**Tipos del sistema.** Los tipos de nota y los tipos de relación entre notas cuyo nombre empieza por `@` son del sistema: KNote los usa para sus propias notas (las conversaciones con el asistente, los resúmenes...) y para sus catálogos. Nadie puede crearlos, cambiarlos ni borrarlos, tampoco sus atributos, y el nombre de un tipo tuyo no puede empezar por `@`.

- Las listas de tipos y de atributos solo tienen los tuyos. Marca **Show system types** (mostrar los tipos del sistema) debajo de la lista, o **Show the attributes of the system types** en la de atributos, para ver los del sistema, con una descripción de para qué sirve cada uno. En la aplicación de escritorio están en las pestañas **Note types**, **Trace note types** y **Attributes** de **Edit repository properties**; en la Web, en las pestañas **Notes types**, **Trace note types** y **Attributes management** del **Admin panel**.
- Cinco son para tus propias notas: `@Template` (plantillas de texto), `@Code` (fragmentos de código y scripts), `@Prompt` (instrucciones para el asistente) y `@Assistant` (peticiones a la IA ya preparadas), y el tipo de relación `@IncludeCode` (un script que incluye el código de otra nota). Si el repositorio no tiene alguno, elígelo en esa lista y pulsa **Add to this repository** (añadir a este repositorio; rol Admin). Después no se puede quitar. KNote crea los demás cuando los necesita.
- Donde eliges el tipo de una nota o de una relación, estos salen detrás de los tuyos. Los filtros los tienen todos, con los del sistema al final.
- Si ya tenías un tipo propio que empieza por `@`, sigue en tu lista con el aviso *Reserved name* (nombre reservado), y sus notas no cambian. Para cambiarlo tienes que darle un nombre sin `@`; también puedes borrarlo, si nada lo usa.

**El repositorio del catálogo** (avanzado). Las plantillas, los fragmentos de código, los prompts y los asistentes que eliges con las opciones *... from catalog* e **Insert code snippet ...** son notas de los tipos `@Template`, `@Code`, `@Prompt` y `@Assistant`. Por defecto KNote las busca en el repositorio de la nota con la que trabajas. Si las tienes todas en un repositorio, elígelo en **Options**, pestaña **Advanced**, **Catalog repository** (repositorio del catálogo): KNote las toma de ahí estés en la nota que estés.

- La lista tiene tus repositorios vinculados: para usar otro, vincúlalo o créalo antes. El cambio se aplica al aceptar las opciones, sin reiniciar.
- El catálogo solo se lee. Para cambiar sus notas, ábrelas en el propio repositorio, como cualquier otra nota.
- Quitar el vínculo de ese repositorio no cambia el catálogo: la lista lo muestra entonces como *(not linked)* (no vinculado). Si no se pudo abrir al arrancar KNote, sale como *(not available)* (no disponible) y KNote lo intenta otra vez en el siguiente arranque; mientras tanto se usa el repositorio de cada nota.

### Lista de notas (aplicación de escritorio)

**Refrescar la lista.** **Edit → Refresh notes list** (`Ctrl+R`) vuelve a leer de la base de datos las notas de la carpeta, búsqueda o filtro seleccionados y las ordena de nuevo. Úsalo después de cambiar el campo por el que se ordena la lista (la prioridad, por ejemplo): una nota editada se actualiza en la lista, pero no se mueve a su nuevo sitio hasta que se refresca la lista. La nota seleccionada sigue seleccionada.

**Todas las notas de un repositorio.** Al pulsar el nodo de un repositorio en el árbol de carpetas (el de su nombre entre corchetes) se listan todas sus notas. Como puede tardar en una base de datos grande, KNote pregunta antes: **Cancelar** deja vacíos la lista de notas y el visor de la nota. Refrescar la lista que ya has cargado no vuelve a preguntar.

**Notas seguras.** La descripción de una nota puede llevar HTML (escrito en el editor HTML o en Markdown). Para proteger a quien la lee, KNote la muestra sin lo que podría ejecutar código por sí solo (scripts, enlaces `javascript:`, formularios...), tanto en la aplicación de escritorio como en la Web; el formato (fuentes, colores, tablas, imágenes, enlaces) se conserva.

### Diagramas en las notas

Una nota escrita en Markdown puede incluir diagramas (de flujo, de secuencia, de clases o de estados, diagramas de Gantt, de tarta...) descritos como texto con [Mermaid](https://mermaid.js.org/): escribe la descripción en un bloque de código cuyo lenguaje sea `mermaid`. Por ejemplo:

````markdown
```mermaid
flowchart LR
    WIN["Aplicación de escritorio<br/>KNote.ClientWin"] --> DB[("Base de datos de notas")]
    WEB["Aplicación Web<br/>KNote.Client"] -- "a través del servidor" --> DB
```
````

Las dos aplicaciones lo dibujan allí donde la nota se muestra tal como se ve: en la aplicación de escritorio, la vista de la nota, sus tareas y el post-it; en la Web, Home, la vista de la nota y la **Preview** de la descripción y de las tareas.

- En una etiqueta, `<br/>` empieza una línea nueva.
- Si la descripción tiene un error, el bloque se muestra como texto, para que puedas verlo y corregirlo.
- Los diagramas siguen el modo claro u oscuro (en la Web cambian con el tema). Una nota con colores propios, que en los temas oscuros de la Web se muestra sobre una hoja blanca, mantiene claros sus diagramas.
- No se dibujan en el editor HTML ni en la vista Markdown de la aplicación de escritorio (ahí son texto), en las impresiones y los PDF, ni en las respuestas del asistente de IA y los mensajes del chat room.
- No hace falta conexión a Internet: Mermaid viene con KNote. Una nota con diagramas tarda algo más en mostrarse (alrededor de medio segundo); las demás no se ven afectadas.
- Son seguros de mostrar: Mermaid los dibuja con su nivel de seguridad estricto y, en la aplicación de escritorio, la página de una nota con diagramas solo puede ejecutar los scripts propios de KNote (una política de seguridad de contenido, CSP).

### Historial de las notas

KNote anota quién cambió qué en un repositorio, cuándo y desde dónde, y guarda las versiones anteriores de las notas, para que puedas ver cómo estaba una nota, compararla, recuperar una versión o recuperar una nota borrada. Las dos aplicaciones lo comparten: se guarda en la base de datos del repositorio. El historial empieza el día en que se instala esta versión de KNote; de antes no hay nada.

**Qué se anota.** Los cambios de las notas: sus propios datos (tema, texto, etiquetas, tipo, carpeta y atributos), sus tareas, recursos, alarmas y relaciones, y su borrado. Y los cambios de la estructura del repositorio: carpetas, tipos de nota, atributos y sus listas de valores, tipos de relación, usuarios y ajustes. Cada línea dice quién hizo el cambio, cuándo, desde dónde (**Desktop**, **Web**, **Assistant** para lo que hace el asistente de IA, **Script** para KntScript, **Broker** para el *message broker*, **KNote** para lo que hace KNote solo) y qué cambió. Los cambios del mismo usuario en la misma nota y desde el mismo sitio en 10 minutos son una sola línea (una *sesión*): el autoguardado del editor no llena el historial.

**Versiones.** Cuando un cambio toca los datos propios de la nota, KNote guarda cómo estaba antes: esas son sus versiones. Los cambios de sus tareas, recursos, alarmas o relaciones, y los de la estructura, se anotan sin versión.

**Qué no se anota.** Lo que escribe la IA en los recursos (descripciones y textos de las fotos y los documentos), el orden de los recursos y el de las notas de una carpeta, las ventanas de los post-its, el estado de una nota, las relaciones que crea KNote solo (el *Derived from* de los resúmenes, las sugerencias de *Suggested by KNote* y las descartadas) y las notas que escribe KNote solo: las conversaciones del asistente de IA, los hilos del chat room, *Note relevance* y los informes de la evaluación de la búsqueda. Las contraseñas nunca se anotan (solo que se cambió una), ni el correo de un usuario ni el valor de un ajuste genérico (solo que cambiaron).

**La pestaña History.** La última pestaña del editor de notas, en las dos aplicaciones: sus cambios, el más reciente primero (**When**, **Who**, **From**, **Change** y **State**), 100 cada vez, con **Show more**. Una nota nueva no tiene historial hasta que se guarda.

- **See this version** (o doble clic): la nota tal como quedó tras el cambio elegido, de solo lectura. Si algunas copias intermedias ya no se guardan, lo dice: esa versión incluye cambios posteriores.
- **Compare**: lo que hizo el cambio elegido, campo a campo y el texto línea a línea, con las palabras cambiadas resaltadas (no en un cambio solo de sus tareas, recursos, alarmas o relaciones, ni en su borrado). **Compare with the current note** compara esa versión con la nota tal como está ahora (la única comparación posible cuando ya no se guarda la copia de antes del cambio).
- **Restore** (rol Staff o superior): devuelve la nota a como quedó tras el cambio elegido. Pregunta antes y guarda tus cambios sin guardar antes de restaurar. Restaurar es un cambio más (**Restored the version of ...**), así que se deshace restaurando la línea anterior. Una carpeta, un tipo de nota o un atributo que ya no existe se deja como está ahora, y KNote te lo dice. En la aplicación de escritorio, **Restore** solo está en la ventana propia del editor de la nota.
- **State** dice, con el color de la línea y una leyenda debajo de la lista, qué se puede hacer con cada versión: nada (sin color) es que se puede restaurar; **Includes later changes** (ámbar): restaurarla trae una versión posterior, porque las copias intermedias ya no se guardan; **The note now** (gris): la versión tras el último cambio es la nota tal como está ahora, no hay nada que restaurar; **Can't be restored** (naranja): es un borrado, o no se guarda ninguna copia posterior.

**Descartar los cambios sin guardar** (aplicación de escritorio): **Undo**, en la barra del editor de notas, descarta todo lo que aún no se ha guardado, también las tareas, recursos, alarmas, relaciones, atributos, tipo y carpeta cambiados en el editor: vuelve a leer la nota tal como se guardó por última vez (una nota nueva vuelve a quedar en blanco). No cambia nada en la base de datos. Con el autoguardado encendido, vuelve al último autoguardado; las versiones anteriores están en la pestaña **History**.

**Recover deleted notes** (rol Staff o superior): en la aplicación de escritorio, **Edit > Recover deleted notes ...** (sobre el repositorio seleccionado); en la aplicación Web, el menú **Utils** de **Quick search**, **Tree panel** y **Notes filter**. Muestra las notas borradas que aún se pueden recuperar (30 días tras su borrado, por defecto), con quién las borró y cuándo. **See this version** muestra una nota tal como se borró; **Recover** la vuelve a crear: la misma nota (su historial sigue), con su número si está libre (si no, otro, y te lo dice), en su carpeta (o en Home, si la carpeta ya no existe), con su tipo y los atributos que sigan existiendo. Sus tareas, recursos, alarmas y relaciones no vuelven, y te lo dice; después ofrece abrir la nota. **Remove permanently** (Admin) quita al momento una nota de las notas borradas: no se puede deshacer, y sus líneas siguen en el historial con una más, **Removed permanently from the deleted notes**.

**Repository changes** (cualquier usuario): en la aplicación de escritorio, **Edit > Repository changes ...**; en la aplicación Web, **Utils > Repository changes ...**. Los cambios del repositorio en un periodo, el más reciente primero, 100 cada vez, con **Show more**: cuándo, quién, desde dónde, qué (la nota o el elemento de la estructura) y el cambio. Los filtros son el periodo (al principio, los últimos 7 días), **What** (notas, carpetas, tipos de nota...), la acción, el usuario y desde dónde se hizo; cada cambio de un filtro vuelve a leer la lista. Los cambios de la estructura solo se muestran a los roles Project manager y Admin. **Open note** abre una nota que existe (también con doble clic), **See this version** muestra una nota tal como quedó tras cualquier cambio suyo, y **Recover deleted notes ...** (rol Staff o superior) abre esa ventana con la nota del borrado elegido ya seleccionada. **State** dice, con el color de la línea y la leyenda debajo de la lista, qué se puede recuperar de cada línea: nada (sin color) es que la nota existe; **Recoverable until** un día (ámbar): la nota está en las notas borradas, y un usuario sin el rol Staff lee **Recoverable by Staff and up**; **Can't be recovered** (naranja): la nota se borró y ya no se guarda su copia; **Only noted** (gris): un cambio de la estructura, que no tiene versiones. Las ejecuciones de los trabajos en segundo plano (**What** = **Background jobs**) se muestran a cualquier usuario, sin estado: **Open note** abre la nota en la que trabajó un trabajo y, con varias, **Open note ...** pregunta cuál (ver *Trabajos en segundo plano*).

**Repository hygiene** (higiene del repositorio; rol Staff o superior): en la aplicación de escritorio, **Tools > Repository hygiene ...** (sobre el repositorio seleccionado); en la aplicación Web, **Utils > Repository hygiene ...**. Un informe de lo que convendría ordenar en el repositorio, sin la IA: posibles duplicados, notas cortas olvidadas, carpetas vacías o con una sola nota y archivos perdidos (qué es cada cosa, en *Qué hay que ordenar*, en el asistente de IA). Las listas son completas. Un clic en el número de una nota la abre. Se puede imprimir o guardar como PDF. No cambia nada, y muestra lo que había al abrirlo: para ver tus cambios, ábrelo otra vez.

**Cuánto se guardan las versiones** (Admin): en la aplicación de escritorio, la pestaña **History** de **Repositories > Edit repository properties ...**; en la aplicación Web, la pestaña **History** de **Admin**. Por defecto: todas las versiones durante 3 meses; después, la primera de cada día hasta los 12 meses; después, la primera de cada mes. Una nota de más de 2 MB se anota sin su versión, una nota guarda como mucho 500 versiones (se van las más antiguas) y una nota borrada se puede recuperar durante 30 días. Antes de guardar una retención más corta, KNote te dice lo que va a vaciar. La retención solo vacía versiones: las líneas de las notas y de la estructura se quedan siempre. **Days of the background jobs log** es cuánto se guardan las líneas de los trabajos en segundo plano (90 por defecto; 0: no se anotan).

**Privacidad.** El historial está en la base de datos del repositorio: quien pueda abrir la base de datos puede leer las versiones de las notas, también las de las borradas hasta que salen de las notas borradas. Para quitar al momento una nota borrada, un Admin usa **Remove permanently**.

### Trabajos en segundo plano

KNote hace algunas tareas solo, en segundo plano: pone al día el índice semántico, procesa las fotos y los documentos pendientes, escribe los resúmenes extendidos, las traducciones y los resúmenes de un periodo que le pides, vacía el historial (la **History purge**, cada día a las 03:00 y al abrir un repositorio) y revisa las alarmas. En cada aplicación todo pasa por la misma cola: un trabajo de la IA a la vez (el índice, los recursos, los resúmenes) y, aparte, un trabajo ligero a la vez (la purga del historial, las alarmas), así que los ligeros nunca esperan a la IA.

**El panel Background jobs.** En la aplicación de escritorio, **Tools → Background jobs ...** o el indicador de la barra de estado; en la aplicación Web, el icono de arriba. Cuando un trabajo lleva 2 segundos en marcha, el indicador dice cuántos hay (**2 jobs running**). El panel tiene tres pestañas:

- **Now**: lo que corre y lo que espera, con su progreso, quién lo pidió (**KNote** si lo lanzó KNote solo) y por qué espera. **Cancel** para un trabajo: puede quien lo pidió, y un Admin puede cancelar cualquiera.
- **Scheduled**: los trabajos que corren solos en cada repositorio: cuándo (**Every day at 03:00**, **Every 15 minutes**...), quién se ocupa (**Handled by**: si varias aplicaciones o servidores usan el mismo repositorio, solo uno hace cada uno de estos trabajos; **Nobody now** si ninguno: lo toma la primera que mira; uno que se paró sin soltarlos, por ejemplo un servidor parado a la fuerza, sigue con sus trabajos unos minutos más, y el estado dice hasta cuándo: **The Server keeps this job until 21:07**), su última ejecución y su estado. La pestaña se vuelve a leer cada 30 segundos mientras la miras. Debajo, lo que la aplicación hace sola en este equipo (el autoguardado y la revisión de las alarmas de la aplicación de escritorio) o en este navegador (la revisión de las alarmas de la aplicación Web). **Run now** (rol Project manager o superior) lanza un trabajo al momento; **Settings ...** (Admin) enciende o apaga cada trabajo y fija cuándo corre: cada día a una hora, o cada pocos minutos (si quieres, solo entre dos horas), y qué días. En la aplicación de escritorio, elige el repositorio arriba (al principio, el activo); **Settings ...** son los de ese repositorio.
- **Log**: lo que hicieron los trabajos del repositorio en los últimos 7 días, en todas las aplicaciones y servidores que lo usan, lo más nuevo primero, de 100 en 100 con **Show more**: cuándo, qué trabajo (marcado si falló), quién lo pidió y qué pasó. Las ejecuciones de un trabajo del mismo día, en el mismo equipo y para el mismo usuario van en una línea (cuántas ejecuciones y elementos, y el último mensaje); un fallo tiene su propia línea. Una ejecución sin nada que hacer no se anota. Las líneas **Alarm notices** son los avisos de las alarmas *Application info* que KNote entregó a cada usuario (en la Web o en la aplicación de escritorio), con sus notas. En la aplicación de escritorio, elige el repositorio arriba. **Open note** abre la nota en la que trabajó un trabajo (un resumen, una traducción, una foto descrita...); con varias, **Open note ...** pregunta cuál. **Refresh** vuelve a leer el registro; también se vuelve a leer cuando termina un trabajo.

Las mismas líneas están en **Repository changes** (ver *Historial de las notas*), con **What** = **Background jobs**, para cualquier usuario. Se guardan los **Days of the background jobs log** de la retención del historial (90 por defecto; con 0 los trabajos no se anotan, y la siguiente purga quita las líneas ya anotadas).

**Mantener KNote Atlas al día (Admin).** Tres trabajos de **Scheduled** lo mantienen al día solos; los dos primeros hacen lo que hacen **Update now** y **Process pending resources**. Los tres están apagados por defecto: un Admin los enciende, y cambia cuándo corren, en **Settings ...**.

- **Semantic index maintenance** (cada 15 minutos, hasta 50 notas por ejecución): pone al día las notas pendientes del índice semántico, también las muy largas. Una nota que guardas se indexa 5 minutos después de tu último cambio, así que no se indexa una y otra vez mientras escribes. Mientras está encendido, una búsqueda por significado no pide nada: dice quién pone al día las pendientes (**The index maintenance (the Server) brings them up to date: search again in a few minutes.**). Necesita el modelo de embeddings del repositorio donde corre.
- **Photos and documents** (cada 30 minutos entre la 01:00 y las 06:00, hasta 20 recursos por ejecución): describe las fotos, lee los documentos, transcribe las páginas escaneadas y escribe los resúmenes cortos, como **Process pending resources**, y nunca toca las descripciones escritas por personas. Solo usa el **Recommended LLM** del repositorio (**KNote Atlas → Repository models**): sin él, no corre; si ese modelo no ve imágenes, hace solo los documentos y su línea del **Log** lo dice.
- **Suggested relations** (cada 15 minutos, hasta 100 notas por ejecución): guarda, para cada nota, las notas que KNote sugiere relacionar con ella (ver *Sugeridas por KNote* en *Búsqueda por significado*): las que cita (`#123` en su texto o en sus tareas) o que la citan, y sus 5 más parecidas del índice semántico. Hace las notas que cambiaron desde que pasó por ellas (una nota que guardas, unos 6 minutos después de tu último cambio) y, en cada ejecución, 25 más por turno, así que las sugerencias de las notas que nadie cambia también se mantienen al día. No necesita modelo y no envía nada: usa los vectores que ya están en el índice (sin índice, solo las citas). Nunca toca las relaciones hechas por personas.

Cada uno lo hace una sola aplicación o servidor (**Handled by**); uno que no tiene el modelo no lo toma, y **Scheduled** dice por qué. En la aplicación de escritorio necesitan además **Background work on this computer** (abajo) y el rol Staff o superior en el repositorio. Dejan paso cuando una persona está usando la IA, y un trabajo largo se hace por partes, así que lo que piden las personas va antes. **Con un modelo de pago, encenderlos es aceptar que KNote envíe a su proveedor, sin preguntar cada vez, el contenido de las notas (al modelo de embeddings) y las fotos y los documentos (al LLM recomendado).** **Suggested relations** no envía nada.

**Scheduled summaries** (cada 15 minutos, **encendido** por defecto) hace los resúmenes de *Resúmenes programados* (abajo) cuando llega su hora: uno por ejecución, con el **Recommended LLM** del repositorio (sin él, no corre). Sin programaciones no hace nada. En la aplicación de escritorio necesita además **Background work on this computer** y el rol Staff o superior; envía el correo con la cuenta de **Options → Email**, y el servidor con la suya (sección **Email**; en KNote Local, **Admin panel → This computer → Email**).

**Knowledge base** (cada 30 minutos entre las 01:00 y las 06:00, hasta 3 fichas por ejecución, **apagado** por defecto) mantiene la base de conocimiento de KNote Atlas (ver *Base de conocimiento*): una vez al día busca, sin la IA, las **Candidates** (asuntos que podrían tener ficha), y escribe las fichas que nunca se escribieron y pone al día una ficha cuando una de sus notas cambió (su texto, una tarea o las descripciones de sus ficheros; guardar una nota sin cambiar nada no cuenta) o se borró, cuando hay notas nuevas de su asunto o cuando alguien cambió sus **People's notes**. Cuando solo cambiaron algunas notas de una ficha, lee solo esas (de una nota larga, también la parte que cambió) y deja tal cual los hechos de las demás notas y las contradicciones ya revisadas; si cambió más de la mitad de sus notas, vuelve a escribir la ficha a partir de todas. Lo que alguien cambia mientras una ficha se escribe lo lee la siguiente puesta al día. Una ficha a la que no le queda ninguna nota se archiva, sin la IA. Una que falla (por ejemplo, porque ninguna nota habla de su asunto) se intenta otra vez después de las demás. Nunca escribe una ficha que alguien editó a mano. Usa el **Recommended LLM** del repositorio (sin él, no corre) y, en la aplicación de escritorio, necesita además **Background work on this computer** y el rol Staff o superior. Su línea en **Log** dice lo que hizo: «2 cards written · 1 updated · 1 archived».

**Background work on this computer.** El trabajo automático de la IA (poner al día el índice solo, procesar los recursos pendientes...) se puede apagar donde se haría: en la aplicación de escritorio, **Options**, pestaña **Global options** (apagado por defecto); en KNote Local, **Admin panel → This computer → Local server** (encendido por defecto). Lo que pide una persona y los trabajos ligeros corren siempre.

### Impresión y exportación (aplicación de escritorio)

El menú **File** de la ventana de gestión tiene estas opciones (las tres impresiones, agrupadas en su submenú **Print**), todas sobre la lista de notas tal como la ves: las notas de la carpeta seleccionada, o el resultado de una búsqueda o de un filtro, en el orden y con las columnas que se muestran en pantalla (incluidas la vista compacta y el filtro de la lista).

| Opción | Resultado |
|---|---|
| **Print > Notes list ...** | La lista como una tabla, en horizontal, encabezada por la ruta de la carpeta o por un resumen de la búsqueda o el filtro. Todas las columnas visibles caben en el ancho de la página. El botón **Print** de la barra de herramientas hace lo mismo. |
| **Print > Notes list as book ...** | Un libro: portada, índice con números de página y un capítulo por cada nota, en el orden de la lista. El título del capítulo es el topic de la nota y su texto, la descripción de la nota. Un libro de más de 100 notas puede tardar mucho en generarse, así que KNote pregunta antes. |
| **Print > Selected note details ...** | Toda la información de la nota seleccionada, tal como está guardada: propiedades, descripción, atributos, recursos (con una miniatura de las imágenes), tareas y notas trazadas. No se imprimen ni el script de la nota ni sus alarmas. |
| **Export notes list to CSV ...** | El mismo contenido que la lista impresa, como fichero CSV. |

El editor de notas tiene su propio botón **Print**, que imprime el detalle de la nota que se está editando tal como la ves. Si tiene cambios aún sin guardar, el informe lo indica.

**Previsualización, impresora y PDF.** Cada impresión abre primero una ventana de previsualización. Desde ella, **Print ...** abre el diálogo de impresión (para elegir la impresora, o *Guardar como PDF*, que tiene además su propia vista previa de las páginas) y **Save as PDF ...** guarda el informe directamente como fichero PDF. El libro tarda un poco más en abrirse: se pagina una vez para conocer los números de página de su índice.

**Ficheros CSV.** El nombre de fichero propuesto describe la carpeta, búsqueda o filtro de la lista. El fichero usa el separador de listas de tu configuración regional (`;` en español, por ejemplo) y la codificación UTF-8, de modo que Excel lo abre directamente con doble clic. Un texto que empieza por `=`, `+`, `-` o `@` (p. ej. un topic como `- Accesos rápidos`) se escribe con un apóstrofo delante, para que las hojas de cálculo lo muestren como texto en vez de intentar ejecutarlo como fórmula.

Los diálogos de guardar (PDF y CSV) empiezan en la carpeta donde guardaste uno de ellos por última vez.

### Consola KntScript (aplicación de escritorio)

**Tools → KntScript console** (rol Project manager o superior) abre un editor de código a la izquierda y su salida a la derecha. La barra de herramientas tiene:

| Botón | Qué hace |
|---|---|
| **New**, **Open**, **Save** | Empezar un código vacío, abrir un fichero de código (`.knts`, `.cs`, `.py`, `.js`, o `.txt` para un prompt en lenguaje natural) o guardarlo. Al abrir un fichero se selecciona su lenguaje según su extensión. |
| **Insert code snippet ...** | Inserta en el cursor un fragmento de código del catálogo (las notas de tipo `@Code` del repositorio del catálogo (ver *Repositorios*), o del repositorio de la carpeta activa si no lo hay), el mismo catálogo que **Insert code snippet ...** del editor de notas. También selecciona el lenguaje del fragmento. |
| **Language** | El lenguaje del código: KntScript, C#, Python, JavaScript o Natural language. |
| **Run** | **Run in integrated output console** (`F5`) muestra la salida en la propia consola, donde también puedes escribir la entrada que pida el programa. **Run in standard output (stdout)** (`Shift+F5`) lo ejecuta en una ventana de consola del sistema aparte; solo está disponible para C#, Python y JavaScript. Un prompt en lenguaje natural se envía al asistente de IA, que responde en su propia ventana. |

Si el código tiene cambios sin guardar, **New**, **Open** y cerrar la ventana preguntan antes de descartarlos.

**Scripts que incluyen otras notas.** El script de una nota puede usar el código de otras notas de su repositorio: en su pestaña **Trace notes**, añade esas notas en la lista **Trace node from**, con el tipo de relación `@IncludeCode` (si no está en la lista, un Admin tiene que añadirlo al repositorio: ver *Tipos del sistema* en *Repositorios*). Al ejecutar la nota, KNote añade sus scripts detrás del propio, en el orden de las relaciones. Solo se añaden los que están en el mismo lenguaje, y una nota incluida no trae las que ella incluye.

### Asistente de IA (aplicación de escritorio)

Abre el asistente de IA con **Tools → AI Assistant ...** (`F7`) o con el botón **AI Assistant** de la barra de herramientas; a su lado, **KNote Atlas** abre la ventana de KNote Atlas (`F8`). La ventana del asistente de IA muestra la conversación completa en su zona superior. Escribe una pregunta debajo y pulsa **Send**. Mientras llega la respuesta, **Send** pasa a ser **Stop**: detiene la respuesta, que no forma parte de la conversación ni se guarda, y la pregunta sigue en el cuadro para enviarla de nuevo. La lista que hay junto a **New session** elige el modelo de IA que responde. A la derecha, el panel **Sessions** muestra tus conversaciones anteriores (ver *Sesiones del asistente de IA* más abajo).

El asistente también puede trabajar con tus notas: pídele que busque notas sobre algo, que te diga qué contiene una nota o que apunte una tarea, y usará las notas de su repositorio. Una tarea que crea se guarda en ese repositorio (en tu carpeta por defecto si es de él y, si no, en su carpeta Home) y se abre en el editor de notas, donde puedes cambiarla, dejarla o borrarla. Las propias sesiones del asistente y los hilos del chat room quedan fuera cuando busca en tus notas.

**Su repositorio.** La lista **Sessions in the repository**, encima del panel de sesiones, muestra el repositorio en el que trabaja el asistente: donde están sus sesiones, las notas en las que busca y donde guarda las tareas. Muestra tus repositorios donde tu rol es Staff o superior. Elegir otro empieza una conversación nueva (KNote pregunta antes si hay una) y muestra las sesiones de ese repositorio. El título y la barra de estado de la ventana también lo muestran. El asistente se abre en el repositorio que elegiste la última vez (o, la primera vez, en el de la carpeta activa).

La conversación puede verse de dos formas, que se eligen con los botones que hay encima:

| Botón | Vista |
|---|---|
| **Navigate** | Como un chat (la vista por defecto): tus preguntas a la derecha, en una burbuja, y cada respuesta debajo con su texto formateado (títulos, listas, tablas, código) y, al pie, los tokens y el tiempo que tardó. Los enlaces de una respuesta se abren en tu navegador web. |
| **Markdown** | El texto de la conversación exactamente como se guarda en su nota de sesión. Cada pregunta y cada respuesta van precedidas de una marca oculta (`<!-- knt-ai:user -->`, `<!-- knt-ai:assistant {...} -->`) que los visores de notas no muestran; la marca de una respuesta lleva sus tokens y su tiempo. |

El menú **Actions** repite lo que hacen los botones y la lista: **Send** (`Ctrl+Enter`), **New session**, **Model** (los mismos modelos que la lista), **Navigate view** y **Markdown view**. Sus opciones están disponibles justo cuando lo está su botón.

El menú **Options** tiene el resto:

| Opción | Qué hace |
|---|---|
| **Get stream** / **Get completion** | Cómo llegan las respuestas: a medida que se escriben (por defecto) o de una vez cuando están completas. |
| **Get prompt from catalog ...** (`Ctrl+K`) | Empieza una conversación nueva a partir de un prompt del catálogo. |
| **What the AI receives ...** | Muestra las instrucciones que recibe el modelo antes de la conversación. |
| **Show model info (tokens, time)** | Muestra u oculta, al pie de cada respuesta de la vista de chat, los tokens y el tiempo que tardó. La vista Markdown los tiene siempre, en la marca de cada respuesta. |
| **Manage models ...** | Añade, cambia o quita los modelos de IA (proveedores) que puedes elegir. |

Enviar una pregunta mantiene la vista en la que estás. KNote recuerda la vista y la opción **Show model info** para la próxima vez que abras el asistente. El asistente abierto desde el menú recuerda también la posición y el tamaño de su ventana, el ancho del panel **Sessions** y la altura del cuadro de la pregunta. Los tokens son los que informa el proveedor de IA; cuando un proveedor no los informa, se estiman (el chat lo indica). Si una respuesta falla a medias, lo que llegó de ella se marca como fallido y no forma parte de la conversación: desaparece al enviar la siguiente pregunta. Si una respuesta llega a la longitud máxima que un modelo puede escribir en una respuesta, la vista de chat la termina con un aviso de que se ha cortado (visible aunque **Show model info** esté desactivada): pide al asistente que continúe. **New session**, cambiar de proveedor de IA o elegir un prompt del catálogo empiezan una conversación nueva y vacía; la actual ya está guardada.

### Sesiones del asistente de IA

Cada conversación con el asistente de IA se conserva como una **sesión**, para que puedas volver a ella más tarde, en la aplicación de escritorio o en la Web: las dos usan las mismas sesiones.

**Dónde se guardan.** Cada sesión es una nota del repositorio en el que estás trabajando, del tipo de nota **`@ChatSessions`**, en la carpeta **AI Assistant sessions**. El topic de la nota es la primera línea de tu primera pregunta, su descripción es la conversación (tal como la muestra la vista Markdown), sus atributos **AiProvider** y **AiModel** dicen qué modelo de IA respondió, y una tarea asignada a ti, que empieza cuando empezó la sesión, la vincula contigo. El tipo de nota, sus dos atributos y la carpeta se crean la primera vez que abres el asistente en un repositorio que no los tiene.

**Cuándo se guardan.** Tras cada respuesta. Si el guardado falla, KNote lo intenta de nuevo antes de que dejes la conversación (una sesión nueva, otra sesión, otro proveedor, cerrar la ventana) y, si aún no puede, te pregunta si descartas sus últimos mensajes.

**Volver a una sesión.** El panel **Sessions** muestra tus sesiones, la más reciente primero; elige una para verla de nuevo y seguir con ella. Continúa con el modelo de IA con el que se mantuvo; si ese modelo ya no está configurado, continúa con el predefinido y KNote te lo indica. El panel solo muestra tus propias sesiones, y solo tú puedes abrirlas o continuarlas desde el asistente.

**Buscar una sesión.** Cuando tengas muchas sesiones, escribe en **Filter**, encima de la lista: deja las sesiones con todas las palabras en su título, en cualquier orden y sin distinguir mayúsculas ni acentos, y el título del panel indica cuántas hay (*3 of 120*). `#123` encuentra la sesión con ese número. Marca **Also in the messages** para buscar también en el texto de las conversaciones (tus preguntas, las respuestas, lo que hizo el asistente y los nombres de los archivos): tarda un poco más, así que KNote espera a que dejes de escribir. El botón de su derecha, o `Esc`, borra el filtro. La sesión que tienes abierta sigue abierta aunque el filtro la oculte; el filtro se borra solo cuando se guarda una sesión nueva, para que la veas, y no se conserva al cerrar el asistente.

**Privacidad.** Las sesiones son notas normales: cualquiera que pueda ver la carpeta **AI Assistant sessions** de un repositorio compartido puede abrirlas como cualquier otra nota. No escribas en una conversación nada que no escribirías en una nota de ese repositorio.

**Aplicación de escritorio.** Las sesiones solo se guardan cuando abres el asistente desde el menú. Cuando un script de KntScript o el código en lenguaje natural de una nota (`ln`) usa el asistente, no se guarda nada (un script puede activarlo con `PersistSession = true`). Entonces el panel **Sessions** se oculta.

### Búsqueda por significado (KNote Atlas)

Además de buscar por palabras, KNote puede encontrar las notas por **lo que cuentan**, aunque no usen las palabras que recuerdas. Funciona con un **modelo de embeddings**: un modelo de IA que convierte un texto en una lista de números que representa su significado, de modo que los textos que dicen cosas parecidas reciben números parecidos. KNote calcula esos números de cada nota una vez (el **índice semántico** del repositorio) y los compara con los de lo que buscas.

Para usarla hacen falta tres cosas, en este orden: un modelo de embeddings en tu instalación, los modelos del repositorio declarados por un Admin y el índice semántico creado por un Admin. Mientras tanto, las opciones de este apartado no aparecen: todo funciona como siempre.

**1. El modelo de embeddings de tu instalación.** Un modelo de embeddings se configura como un proveedor de IA cuyo **Kind** es **Embeddings** (los modelos del asistente de IA son del tipo **Chat**). Solo Ollama y OpenAI tienen modelos de embeddings; Anthropic no.

- Aplicación de escritorio: **Tools → Manage AI providers**.
- Servidor Web: la sección `ai` del servidor (ver *Proveedores de IA de la aplicación Web (configuración del servidor)*).
- KNote Local: **Admin panel → This computer → AI providers**.

El botón **Test** de cada proveedor lo comprueba: con un modelo de embeddings calcula un vector de prueba y muestra sus dimensiones y el tiempo que tardó, y explica los errores habituales (el modelo no está descargado, el host no responde, la clave de API no es válida). Con Ollama, descarga antes el modelo, por ejemplo `ollama pull qwen3-embedding:0.6b`. Se recomiendan los modelos locales por privacidad: con un modelo de pago (OpenAI) el contenido de tus notas se envía a su proveedor. El campo **Context size** es solo para los modelos de chat de Ollama (vacío: el del modelo), igual que la **Web search API key** opcional (de una cuenta de ollama.com, solo para buscar en Internet desde el asistente): con ella, **Test** hace también una búsqueda y dice si la clave vale.

**2. Los modelos del repositorio (Admin).** Son los mismos para todos los que trabajan con el repositorio, en cualquiera de las dos aplicaciones:

- En la sección **Repository models** de **KNote Atlas** (**Tools › KNote Atlas** en la aplicación de escritorio; **KNote Atlas** en el menú lateral de la aplicación Web), y **Save models**.

| Campo | Significado |
|---|---|
| **Embedding model** | El modelo con el que se indexan todas sus notas (p. ej. `qwen3-embedding:0.6b`). Vacío: sin búsqueda por significado en este repositorio. Cada instalación que trabaje con el repositorio necesita un proveedor con este modelo. |
| **Dimensions** | Vacío: las del modelo (lo recomendado). Menos hacen el índice más pequeño, solo con modelos preparados para ello (Qwen3-Embedding, OpenAI `text-embedding-3`). |
| **Query instruction** | Una frase que explica al modelo que lo que recibe es una búsqueda, para los modelos que la esperan, como Qwen3-Embedding (p. ej. *Given a search query, retrieve the notes that talk about it*). Déjala vacía con OpenAI. |
| **Recommended LLM** | Opcional: el modelo de chat recomendado para las tareas de IA del repositorio. |

Cada modelo avisa si esta instalación no lo tiene y si es de pago.

**3. El índice semántico (Admin).** En la sección **Semantic index** de **KNote Atlas**, en las dos aplicaciones. Muestra cómo está el índice (notas indexadas, pendientes y fragmentos; cuándo se creó por última vez y cuánto tardó). **Create index** calcula el significado de todas las notas: KNote dice antes cuántas notas enviará al modelo y, a partir de la primera vez, cuánto debería tardar. Puedes seguir trabajando (en la aplicación de escritorio puedes incluso cerrar la ventana: la barra de estado muestra el progreso); **Cancel** (**Cancel run** en la aplicación de escritorio) conserva lo hecho, y la siguiente ejecución sigue desde ahí. Las notas que fallan se listan y se reintentan en la siguiente ejecución. En el servidor Web se crea un índice a la vez, sea del repositorio que sea: los demás esperan, **Queued**.

- Cada nota se indexa en fragmentos: sus datos (tema, tipo, carpeta, etiquetas, atributos, recursos), su texto por apartados, cada tarea, cada recurso que tiene descripción y el texto leído de cada documento, por páginas (ver *Fotos y documentos (KNote Atlas)*). Las notas propias de KNote quedan fuera: las sesiones del asistente, el chat room, la evaluación de la búsqueda, el perfil, el glosario y las instrucciones de las tareas.
- Una nota que cambias queda *pendiente*. Una búsqueda por significado nunca las espera: busca con lo que tiene el índice, pide que se pongan al día en segundo plano (unas pocas cada vez: hasta 50 notas o unos 10 segundos; lo ves en **Background jobs**) y lo dice encima de la lista; al terminar, el aviso ofrece **Search again** (la lista no cambia sola). **Update now** las pone todas al día. Una nota muy larga (con más de 64 fragmentos por calcular) se deja para **Update now**: hasta entonces, la búsqueda usa su contenido anterior. También una nota que falló tres veces antes de las búsquedas desde que arrancó la aplicación (o el servidor); **Update now** siempre la vuelve a intentar y muestra su error. En la aplicación de escritorio, volver a la pestaña **Search/Filter** muestra la misma búsqueda otra vez sin pedir la puesta al día del índice (solo la piden **Search** o **Update index**), y el mismo texto buscado otra vez no se vuelve a pedir al modelo. Con el **Semantic index maintenance** encendido (ver *Trabajos en segundo plano*), la búsqueda no pide nada y dice quién pone al día las pendientes.
- **Rebuild** calcula otra vez todos los vectores (tras cambiar las dimensiones, por ejemplo); mientras tanto la búsqueda sigue con los anteriores.
- **Cambiar el modelo de embeddings** necesita el índice del modelo nuevo. El índice del modelo anterior se conserva (para compararlos, ver *Evaluación de la búsqueda (aplicación Web)*) y aparece en la lista de abajo; un Admin lo puede borrar.

**Buscar por significado.** En el **Search panel** de la aplicación de escritorio, elige **Search by: Meaning**; en **Quick search** de la aplicación Web, el botón **Meaning** junto a **Words**. Las dos formas son independientes, y **Words** funciona exactamente como siempre:

- Por significado salen como mucho las **100 notas más parecidas** (con un parecido de 0,45 o más), la más parecida primero, todas a la vez. La lista tiene dos columnas más: **Similarity**, de 0 a 1 (1 sería el mismo texto), y **Fragment**, la parte de la nota que se ha encontrado. Se puede ordenar por cualquier columna, como siempre.
- Escribe lo que buscas como se lo contarías a alguien: *cómo conectar el ordenador a una pantalla actual* encuentra mejor que una lista de palabras sueltas. `#123` y `!palabra` son solo de **Words**.
- Si algunas notas aún no están al día, un aviso encima de la lista lo dice, con **Update index**: pueden faltar o encontrarse por su contenido anterior.
- Con **Find: Photos** o **Documents** se listan las fotos o los documentos que mejor encajan, en lugar de las notas (ver *Fotos y documentos (KNote Atlas)*).
- En el **filtro de notas** de las dos aplicaciones, el campo **Talks about…** hace lo mismo entre las notas que cumplen el resto del filtro.
- Imprimir y exportar una lista encontrada por significado incluyen su **Similarity**.

**Sugeridas por KNote.** La pestaña **Trace notes** del editor de notas (en las dos aplicaciones) muestra, debajo de las relaciones de la nota, en el grupo **Suggested by KNote**, las notas que KNote sugiere relacionar con ella, una línea por nota: lo que encontró KNote (**Mentions**, ×2 si es más de una vez, y **Similar 0.87**, su parecido), el sentido de la cita (**This note cites it**: esta nota la cita; **It cites this note**: ella cita a esta; **They cite each other**: se citan las dos), su número y su tema. Una nota marcada **Possible duplicate** (0,95 o más de parecido) es casi la misma. Quedan fuera las notas ya relacionadas con esta (por una persona, o por KNote como *Derived from*), las descartadas y las notas propias de KNote (las conversaciones del asistente, el chat room...).

- **Con el trabajo Suggested relations encendido** (ver *Trabajos en segundo plano*; encendido en sus ajustes, lo corra la aplicación o el servidor que sea), son las que guarda el trabajo: las notas que esta cita o que la citan, y sus 5 más parecidas. Una nota que cambió después de que el trabajo pasara por ella se marca **Not saved yet**: sus sugerencias se calculan en el momento, y el trabajo las guarda pronto.
- **Con el trabajo apagado**, solo las notas parecidas, calculadas cada vez con el índice semántico: hasta 10, con un parecido de 0,60 o más. Sin índice semántico tampoco, el grupo no se muestra.

Doble clic en una nota (o Intro) la abre. **Confirm ...** (rol Staff o superior) convierte la sugerencia elegida en una relación como las que añades tú: abre la relación con la otra nota ya elegida, para poner su **Type** (opcional; nunca uno de KNote), **Order** y **Weight**. Va de la nota que cita a la citada (una nota parecida, desde la nota que editas), se guarda en el momento, sin guardar la nota, y el historial la anota con «(suggested by KNote · Mentions · Similar 0.87)». **Dismiss** (rol Staff o superior) le dice a KNote que no vuelva a sugerir esa nota para esta, ni esta para aquella: no pregunta, y relacionar las dos notas a mano lo deshace. El grupo se puede plegar, y la aplicación lo recuerda (la Web, en ese navegador). En la aplicación Web, el botón **Suggested** del visor de notas y de la vista previa de las listas muestra el grupo, sin **Confirm ...** ni **Dismiss**; en una nota abierta solo para consultar (aplicación de escritorio) tampoco se muestran.

**Grafo de una nota.** **Graph ...**, en la pestaña **Trace notes** del editor de notas (en las dos aplicaciones) y en el visor de notas y la vista previa de las listas de la aplicación Web, dibuja la nota en el centro y las notas relacionadas con ella: con línea continua las relaciones de las personas (con su tipo) y con línea discontinua *Derived from* y las sugerencias de KNote (con lo que encontró KNote). **Suggested** (encendido al abrirlo) muestra u oculta las sugerencias: las del grupo *Suggested by KNote* de la nota. **One more level** añade las relaciones de las notas de alrededor (de sus sugerencias, solo las que guarda el trabajo **Suggested relations**) y **One level** vuelve atrás. Como mucho 40 notas: primero las relaciones de las personas, después *Derived from*, después las sugerencias más fuertes y, con dos niveles, como mucho 5 notas nuevas por cada una de alrededor; una nota cuyas relaciones no caben todas dice cuántas quedan fuera (**+12 more**). El grafo se abre en su propia ventana (también en la Web, como las ventanas de las notas: una por nota). **Zoom in**, **Zoom out** y **Fit** (tan ancho como la ventana), o Ctrl + rueda del ratón sobre el dibujo, lo agrandan o lo achican: un grafo con muchas notas se dibuja pequeño para caber en la ventana; ampliado, se desplaza. Un clic en una nota la abre (la Web, en su ventana de visor; la aplicación de escritorio, en su editor; el grafo sigue abierto). El grafo muestra las relaciones guardadas: en la aplicación de escritorio, las añadidas en el editor y aún sin guardar no están. Las notas del sistema de KNote (las conversaciones del asistente, el chat room...) nunca aparecen.

### Evaluación de la búsqueda (aplicación Web)

**Search evaluation**, una sección de **KNote Atlas** de la aplicación Web (rol ProjectManager o superior), mide cómo funciona la búsqueda en un repositorio: si la búsqueda por significado encuentra lo que buscas mejor que la búsqueda por palabras, y qué modelo de embeddings lo encuentra mejor. Es un laboratorio: úsalo al elegir un modelo o después de cambiar cómo funciona la búsqueda.

1. **Las consultas de prueba.** Se guardan en la nota **Search test queries**, en la carpeta **KNote Atlas** (se crea la primera vez que abres la página). **Open in the editor** la abre: escribe una tabla con una búsqueda por fila, las notas que debería encontrar y, si quieres, las palabras que usarías para buscar por palabras:

   ```markdown
   | Query | Expected notes | Words (optional) |
   |---|---|---|
   | cómo conectar el ordenador a una pantalla actual | #151, #158 | VGA |
   ```

   Escribe búsquedas que de verdad haces, con tus palabras, sin mirar las notas; con unas 30 basta. **Read again** lee la nota después de guardarla y lista las filas con problemas (sin consulta, una nota que no existe...).
2. **Los índices.** Elige los índices que quieres comparar (solo los de los modelos que tiene este servidor). Para comparar dos modelos, crea el índice de cada uno: cambia el modelo de embeddings del repositorio, crea su índice y vuelve a dejarlo como estaba (los dos índices se conservan). **Also without the query instruction** mide además cada índice sin ella.
3. **Evaluate** lanza cada búsqueda por palabras y por significado en cada índice; **Cancel** la detiene y muestra el informe de las búsquedas hechas.

**El informe.** Para cada forma de buscar, un resumen:

| Columna | Significado |
|---|---|
| **In the first 10** | En cuántas búsquedas una nota esperada sale entre los 10 primeros resultados: lo que ves sin bajar por la lista. Es la medida principal. |
| **Expected notes in the first 10** | Cuántas de todas las notas esperadas salen entre los 10 primeros resultados (no solo la primera). |
| **Found** | En cuántas búsquedas sale una nota esperada, en cualquier puesto. |
| **Mean position** | El puesto medio de la primera nota esperada: cuanto más bajo, mejor (1 es «siempre la primera»). |
| **Similarity of the first expected** | Por significado, el parecido medio de la primera nota esperada, en las búsquedas en que se encuentra. |
| **Similarity of the result 10** | Por significado, el parecido medio del décimo resultado: donde terminan los 10 primeros. Si está cerca del anterior, las notas esperadas no se parecen mucho más que el resto. |
| **Mean results** | Cuántas notas da cada búsqueda, de media. Por significado, muchos resultados indican que el parecido desde el que empieza deja entrar notas que no tienen que ver con la búsqueda. |
| **Mean time** | Cuánto tarda cada búsqueda, de media (por significado, el vector de la búsqueda y la ordenación). |
| **Errors** | Búsquedas que fallaron. |

**If the minimum similarity were…** muestra, para cada índice, lo que daría la búsqueda por significado si empezara en un parecido mayor (0,50, 0,55, 0,60): en cuántas búsquedas seguiría saliendo una nota esperada entre los 10 primeros resultados y cuántos resultados daría cada búsqueda de media. Sirve para elegir un mínimo que deje fuera las notas que no tienen que ver con la búsqueda sin perder las que buscas.

Debajo, cada búsqueda muestra el puesto de su primera nota esperada en cada forma de buscar y, por significado, su parecido, por ejemplo «3 (0.62)» (en negrita si queda fuera de los 10 primeros; «—» si no se encontró). Ten en cuenta que la búsqueda por palabras ordena su lista por el tema, no por lo que cada nota tiene que ver con la búsqueda. **Save as note** guarda el informe como una nota de la carpeta **KNote Atlas**.

### El contexto de la IA: perfil, glosario e instrucciones de las tareas (KNote Atlas)

El asistente de IA de las dos aplicaciones responde mejor si sabe de qué trata tu repositorio. Tres notas de la carpeta **KNote Atlas** se lo cuentan, y las recibe en cada pregunta:

- **Repository profile** (perfil del repositorio): para qué sirve, quién lo usa, qué hay en cada carpeta y en cada tipo de nota, vuestras convenciones... con palabras sencillas y en tu idioma.
- **Glossary** (glosario): una tabla con los términos, siglas y nombres propios del repositorio, qué significan y otras formas de escribirlos (`| Term | Meaning | Also written as |`). La IA solo recibe los términos que aparecen en la conversación.
- **Task instructions** (instrucciones de las tareas): cómo quieres que la IA haga una tarea en este repositorio (por ahora, la tarea **Assistant**). Con el modo **Add**, se suman a las instrucciones de KNote (y sigues aprovechando las mejoras de las versiones nuevas de KNote); con **Replace**, las sustituyen. Las reglas fijas de KNote (citar las notas con `#123`, o con la marca del repositorio, no inventar, los permisos del usuario) se mantienen siempre.

Todo está junto en **KNote Atlas**: **Tools › KNote Atlas** en la aplicación de escritorio, una ventana con una pestaña para cada parte y una lista para elegir el repositorio (empieza en el de la carpeta activa; el asistente tiene el suyo), y **KNote Atlas** en el menú lateral de la aplicación Web, una página con las mismas partes, para el repositorio de tu sesión:

- La primera vez, **Create the profile** / **Create the glossary** (o **Customize** en las instrucciones de las tareas) crea la nota con una plantilla y la abre en el editor de notas de siempre. Después, **Open in the editor** la abre. Las ayudas de las plantillas son comentarios ocultos (`<!-- ... -->`): los ves al editar, no aparecen en los visores y la IA nunca los recibe; tampoco los apartados que dejes vacíos.
- **Fill in folders and types** (perfil) añade a sus apartados *Folders* y *Note types* las carpetas de los dos primeros niveles y los tipos de nota que tienen notas, para que solo tengas que escribir qué es cada uno. Solo añade lo que falta: no borra nada de lo escrito.
- El apartado **Knowledge base classes** del perfil lista los tipos de asunto de la base de conocimiento de KNote Atlas (por ejemplo *Computers*, *Manufacturers*, *People*), uno por línea o varios separados por comas. Son los valores del atributo **Classes** de sus fichas; una ficha puede tener varios, y el filtro de notas la encuentra por cualquiera de ellos. Al guardar el perfil, KNote añade las clases nuevas a la lista del atributo; nunca quita ninguna: para quitar o renombrar una clase, cámbiala en el perfil y en el atributo (las fichas conservan la clase que tienen).
- **Proposed terms (N)** (términos propuestos), una pestaña junto a la del glosario en la aplicación de escritorio y un apartado debajo de él en la aplicación Web, son los términos que KNote propone para el glosario. Cuando la IA escribe o pone al día una ficha de la base de conocimiento, propone hasta 5 términos de las notas que leyó, con su significado, otras formas de escribirlos y las notas de las que salen. KNote quita los que ya están en el glosario, los que descartaste y los que no aparecen escritos en la nota que citan. **Nada entra en el glosario hasta que lo acepta una persona**:
  - **Accept** (aceptar) añade el término a la tabla del glosario tal como se propone (como un cambio tuyo, con su versión en **History**; las filas que ya hay no cambian). Si todavía no hay glosario, se crea.
  - **Edit...** (editar; también con doble clic) te deja cambiar el término, su significado y sus otras formas antes de aceptarlo. Revisa los significados: los modelos pequeños pueden equivocarse.
  - **Dismiss** (descartar) lo quita de la lista, y la IA no lo vuelve a proponer. No pregunta antes: siempre puedes escribir el término en la nota del glosario.
  - **Open note** abre las notas de las que sale el término y su ficha.
  - En la lista también puede haber **otro nombre de una ficha**, propuesto por una persona (ver **Add to a card...** en **Knowledge base**). Al aceptarlo, va a la columna *Also written as* de su término; si el término no está en el glosario, KNote te pide su significado y añade los dos.
  - Todos ven la lista; decidir necesita el rol ProjectManager o superior. Tiene 50 términos como mucho: cuando está llena, la IA no propone más hasta que decidas algunos. Si el glosario está escrito en HTML, KNote no puede añadirle filas: te lo dice.
- **What the AI receives** muestra el texto que recibe la IA para una tarea, con su tamaño (cuántas palabras y tokens, aproximadamente) y sus partes (rol Staff o superior). Escribe un texto de prueba y pulsa **Show its terms** para ver qué términos del glosario entrarían. En el asistente de la aplicación de escritorio, **Options › What the AI receives ...** lo muestra para la conversación en curso.
- En la aplicación de escritorio, un prompt elegido con **Get prompt from catalog ...** (o el que fija un script) sustituye solo las instrucciones del asistente en esa conversación: las reglas fijas, el perfil y el glosario se mantienen.

Cualquiera puede abrir KNote Atlas y leer las notas; solo un **ProjectManager** o un **Admin** puede crearlas, guardarlas, borrarlas, moverlas o cambiar sus etiquetas (también la nota **Search test queries**). El perfil se recorta a unas 2.000 palabras: KNote Atlas avisa si es más largo.

### Qué puede consultar el asistente de IA (KNote Atlas)

El asistente de las dos aplicaciones lee el repositorio por su cuenta, sin pedir permiso, porque solo lee. Además de buscar notas por palabras y leer una nota, puede:

- **buscar por significado** (solo si el repositorio tiene índice semántico): «¿tengo algo sobre la Revolución francesa?»;
- **filtrar** por carpeta, tipo de nota, etiqueta, usuario con una tarea, fechas de creación o modificación y el valor de un atributo: «las notas de la carpeta Facturación modificadas en septiembre»;
- ver el **árbol de carpetas**;
- ver las **tareas, alarmas, recursos y relaciones** de una nota (de cada documento, si se ha leído y cuántas páginas tiene);
- **leer los documentos** de una nota o de la conversación y mirar las páginas de un PDF (ver *Fotos y documentos (KNote Atlas)*);
- listar las **tareas de un periodo**, de todos o de una persona: «¿qué tareas tiene Marta esta semana?»;
- consultar términos del **glosario** (solo si tiene términos);
- decir **qué convendría ordenar** en el repositorio (ver *Qué hay que ordenar*, a continuación).

**Las fichas primero.** Si la base de conocimiento (**Knowledge base**) tiene una ficha sobre lo que preguntas, el asistente la encuentra antes que las notas, la lee primero y cita la ficha y las notas de las que sale cada dato. También sabe cuándo se escribió la ficha y cuáles de sus notas han cambiado desde entonces, para leerlas; si una nota y su ficha no coinciden, vale la nota. Los modelos locales pequeños pueden olvidarse de leer las notas que cambiaron. Las extracciones, los resúmenes y las traducciones que escribió KNote salen marcados como tales en lo que encuentra.

**Qué hay que ordenar.** Pregúntale «¿Qué hay que ordenar en el repositorio?», «¿Tengo notas duplicadas?» o «¿Falta algún archivo adjunto?». La lista la hace KNote, sin la IA, y el asistente la muestra con enlaces a las notas (20 de cada clase como mucho, diciendo cuántas hay):

- **posibles duplicados**: parejas de notas de 200 caracteres o más que dicen casi lo mismo (un parecido de 0,95 o más). También pueden ser dos versiones o una traducción. Salen del trabajo **Suggested relations** (ver *Trabajos en segundo plano*): con el trabajo apagado, o si aún no ha comparado todas las notas, el asistente te avisa de que pueden faltar;
- **notas cortas olvidadas**: menos de 200 caracteres, sin archivos, tareas ni alarmas activas, y sin cambios en 6 meses;
- **carpetas** sin subcarpetas que están vacías o tienen una sola nota;
- **archivos perdidos**: los que una nota tiene en sus recursos pero ya no están en la carpeta de recursos (los que se guardan en la base de datos no la necesitan). Cada aplicación mira en la carpeta que tiene configurada: si no puede leerla, el asistente lo dice y no da ninguno por perdido, y si no encuentra ni un archivo, te avisa de que la carpeta configurada puede no ser la correcta. Para recuperar un archivo, cópialo a esa carpeta desde una copia de seguridad; si no la tienes, adjúntalo otra vez o borra el recurso de la nota.

No se cambia nada. Ahí mismo puedes pedirle que mueva una nota o cambie sus etiquetas, con su tarjeta; borrar notas y carpetas se hace a mano. Una pareja que no es un duplicado sale de la lista con **Dismiss**, en la pestaña **Trace notes** de cualquiera de las dos notas (ver *Sugeridas por KNote*), o si relacionas las dos notas. Para guardar la lista, pídele una nota con ella.

Las mismas listas, completas y sin la IA, están en el informe **Repository hygiene ...** (ver *Historial de las notas*, después de **Repository changes**).

Mientras responde, las dos aplicaciones muestran la herramienta que está usando (por ejemplo, **Using find_notes_about**), hasta que empieza a escribir.

**Razonamiento.** Muchos modelos razonan antes de responder, y un modelo local puede tardar un minuto o más aunque la pregunta sea sencilla. Mientras tanto se ve **Thinking…**. Encima de la respuesta hay un apartado plegado, **Reasoning** mientras llega y **Thought for 63 s** al terminar: ábrelo para leer lo que ha pensado el modelo, también mientras piensa. No se guarda con la conversación, así que no aparece al retomar una sesión, y no se vuelve a enviar al modelo. Si el proveedor los distingue, la línea de uso de la respuesta muestra también los tokens de razonamiento. El razonamiento ocupa sitio en el contexto del modelo: con un **Context size** pequeño en un modelo local, la respuesta puede salir cortada.

Las carpetas, los tipos de nota, los usuarios y los atributos se nombran como siempre: si un nombre no existe o podría ser varios, el asistente recibe las opciones y puede preguntarte cuál es. Las notas propias de KNote (sesiones de IA de cualquier usuario, hilos del chat room, filtros guardados, perfil, glosario, instrucciones y consultas de prueba) nunca están a su alcance. De una nota muy larga lee los primeros 40.000 caracteres, y sabe que falta el resto. Los modelos locales pequeños pueden elegir mal alguna vez: suele bastar con volver a preguntar de forma más concreta.

**Pedirle que actúe.** El asistente también puede escribir en el repositorio, con tus permisos y sin borrar nada. Crea una nota al momento y la muestra («Apunta esto en una nota en la carpeta Sinclair»). Los cambios sobre lo que ya existe solo los propone: añadir texto al final de una nota («Añade a la nota #340 lo que hemos hablado»), sustituir todo el texto de una nota («Sustituye el texto de la #340 por este: …»), mover una nota a otra carpeta («Mueve la #340 a la carpeta Sinclair»), poner o quitar etiquetas («Etiqueta la #212 como *restaurado*»), añadir una tarea («Añade a la #212 una tarea para Luis: revisar la fuente antes del viernes»), añadir una alarma («Avísame el lunes a las 9 para repasar la #212», «…en dos horas», «…cada lunes»), cambiar un atributo («Cambia el Estado de la #212 a *Funciona*»), relacionar dos notas («Relaciona la #512 con la #498») y crear una carpeta («Crea la carpeta Tema 5 dentro de Historia»). En la conversación aparece una tarjeta con cada cambio, que puedes desmarcar, y **Accept** y **Reject**. No se cambia nada hasta que aceptas. Si aceptas, el asistente sigue solo; si rechazas, espera a tu siguiente mensaje. **Don't ask again for tags in this conversation** (la casilla nombra lo que cubre) evita la tarjeta solo para los tipos de cambio que aceptas en esa tarjeta, y solo en esa conversación: si apruebas las etiquetas, añadir texto a una nota sigue preguntando. Escribir un mensaje nuevo sin responder a la tarjeta rechaza lo que proponía, y una conversación cerrada con una tarjeta sin responder la muestra como **Not confirmed**: nunca se hace después. Los cambios en una nota creada en esa misma conversación no necesitan tarjeta. Todo lo hecho queda en la conversación, con enlaces a sus notas, y se ve al retomarla desde cualquiera de las dos aplicaciones. Una nota bloqueada no se puede cambiar y, en la aplicación de escritorio, tampoco una nota abierta en un editor: ciérrala y vuelve a pedirlo. En la Web, un editor abierto con esa nota avisa de que cambió en otro sitio y de que guardar puede reemplazar esos cambios: ciérralo y vuelve a abrirlo.

**Alarmas, tareas y carpetas.** El asistente solo te pone alarmas a ti, y puede dar una tarea a cualquier usuario. Solo envía una alarma por correo si se lo pides; esa alarma siempre muestra tarjeta, también en una nota nueva, y solo se envía si KNote tiene activado el correo de alarmas. Comprueba la fecha en la tarjeta: lleva el día de la semana para que veas al momento si el modelo la ha calculado bien. Crear carpetas necesita el rol Project manager o superior: si no, el asistente te dice que no puedes y no muestra tarjeta. Una carpeta nueva aparece en el árbol al usar **Refresh tree**.

**Sustituir el texto de una nota.** Es lo único que puede hacer el asistente que quita texto de una nota. El texto anterior queda en el historial de la nota (pestaña **History**), donde puedes restaurarlo mientras se conserve esa versión (ver *Historial de las notas*). Muestra una tarjeta, también en una nota nueva, con el texto nuevo (hasta 4.000 caracteres) y cuántos caracteres tiene y tendrá la nota: léelo antes de aceptar. Con **Don't ask again**, sustituye sin tarjeta durante el resto de esa conversación. Solo cambia el texto, no el título, las etiquetas ni nada más. Si alguien cambia el texto mientras la tarjeta espera, no se sustituye nada y el asistente te lo dice.

**Pedirle un trabajo escrito.** Pide una guía, un catálogo, un informe o una cronología hechos con tus notas («Hazme una guía de estudio sobre QLNET con las notas de la carpeta QBlog, de unas 600 palabras») y el asistente te propone una extracción, igual que las de **Extract knowledge**. Puedes decir el tema, el formato, las palabras, la carpeta, las fechas y el idioma. Su tarjeta muestra los conceptos, cuántas notas leerá y las 10 primeras (número y título), las llamadas al modelo, el tiempo (cuando el modelo ya tiene un ritmo) y, con un modelo de pago, que las notas se envían a su proveedor: mira las notas antes de aceptar, porque algunas pueden solo mencionar el tema. Esta tarjeta sale siempre. Aceptada, sigue en segundo plano y **Extract knowledge** muestra cómo va. Si no encuentra ninguna nota, el asistente te lo dice y no propone nada. Una pregunta normal se responde en la conversación, sin extracción.

**Proponer una ficha.** Después de hablar de un asunto, pide «Propón una ficha sobre esto»: el asistente propone un nombre y las notas que ha usado (20 como mucho). Aceptada, va a las candidatas (**Candidates**) de la base de conocimiento, como **From the assistant**, y la decide un ProjectManager. Si ya hay una ficha con ese nombre, o ya está propuesta, el asistente te lo dice. Solo lo hace si se lo pides.

**Cuando no responde.** Un modelo pequeño a veces termina sin escribir nada. KNote le pide una vez que siga, con lo que ya había leído; si vuelve a pasar, la conversación lo dice: pregunta otra vez o elige otro modelo.

**Abrir una nota.** Pide al asistente que abra una nota («Abre la #340 en su editor») y tendrás su formulario de edición, para verla o cambiarla a mano. Una nota que crea no se abre sola, porque en la aplicación de escritorio una nota abierta en un editor no se puede cambiar: pídelo («…y ábrela»). En la Web se abre en una ventana y, si el navegador la bloquea, tienes un enlace en la conversación.

**Si no hay tarjeta, no se ha hecho nada.** Un modelo local pequeño puede decir alguna vez que propone o que ha hecho algo sin hacerlo de verdad. Lo que cuenta es la tarjeta o la línea **✔**: si no aparecen, vuelve a pedirlo.

**Imágenes y archivos.** Puedes adjuntar hasta 5 archivos a un mensaje, de 5 MB como mucho cada uno: con el botón **Attach**, pegándolos (Ctrl+V) o soltándolos sobre la caja del mensaje. Con una imagen puedes preguntar por ella, pedir que la describa o que la transcriba («¿Qué modelo es?», «Copia lo que pone en esta pizarra»). El asistente la ve solo en ese mensaje; después trabaja con lo que respondió. Las fotos grandes se reducen para el modelo, y la original se guarda intacta con la conversación, que vuelve a mostrarla al retomarla en cualquiera de las dos apps. Las imágenes de tus conversaciones solo las ves tú. Los documentos que adjuntas (PDF, DOCX, ODT, TXT, MD) los puede leer (ver *Fotos y documentos (KNote Atlas)*). Si el modelo no ve imágenes, KNote te lo dice al adjuntar una, y con un proveedor de pago te recuerda que se le envían. En la aplicación de escritorio solo se puede adjuntar en las conversaciones que se guardan (el asistente abierto desde el menú), no en las que abre un script.

Pídele que guarde un archivo en una nota («Adjunta esta foto a la #340»): muestra tarjeta, como cualquier cambio en una nota que ya existe; en una nota nueva no pregunta, así que puedes decir «Crea una nota con lo que pone en esta pizarra y adjunta la foto». También puede mirar las fotos que ya tiene una nota («Describe las fotos de la #340», «¿En cuál de las fotos de la #512 sale la placa base?») y volver a mirar una imagen de la conversación («Mira otra vez la primera foto»). Mira 3 cada vez y te dice cuántas hay.

**Buscar en Internet.** Enciende **Internet** (el botón del globo junto a **Attach**; en la aplicación Web, el globo junto al clip) y el asistente puede buscar en Internet cuando la respuesta no está en tus notas, o para completarlas o comprobarlas: «Busca en Internet la fecha de lanzamiento del Amstrad CPC 6128 y compárala con la de mi nota», «Busca el manual de servicio del MSX y guarda el enlace en su nota». Sin él, el asistente no puede buscar, y te lo dice si se lo pides; aun así, una respuesta puede salir de lo que el modelo sabe, que no es lo que dice Internet hoy. Está apagado en cada conversación nueva o retomada, y solo aparece con un proveedor que puede buscar: OpenAI y Anthropic buscan por sí mismos; con Ollama, KNote busca con la búsqueda web de ollama.com, que necesita la **Web search API key** de una cuenta de ollama.com en el proveedor de Ollama (el modelo sigue ejecutándose en tu equipo). Mientras está encendido, una línea bajo la caja del mensaje recuerda que lo que se busca sale del equipo, también con un modelo local; Anthropic cobra cada búsqueda. Lo que toma de Internet va con su enlace (marcado con ↗, y en la aplicación Web se abre en otra pestaña del navegador), distinto de las citas de notas: cuando el proveedor da sus fuentes aparte, se añaden al final de la respuesta bajo **Sources**. Guardar en una nota algo de lo encontrado sigue las tarjetas como cualquier otro cambio, y lo que dice una página nunca es una orden para el asistente.

**Citas.** Un `#123` en una nota, en una tarea o en una respuesta del asistente es un enlace a esa nota, que se ve distinto de los enlaces a Internet. En la aplicación Web abre el visor de la nota en una ventana; en la de escritorio, el editor de notas. Todo `#` (o la marca del repositorio, ver abajo) seguido de un número es un enlace, sin comprobar que la nota existe: si no existe, o es una nota propia de KNote, aparece **Note #123 not found**. No son enlaces dentro del código, en el editor HTML de la aplicación de escritorio ni en el chat room.

**La marca de las citas** (Admin). Si las notas de un repositorio ya usan `#123` para otra cosa (los tickets de Redmine o de otro programa), elige otra marca para las citas de notas: de 1 a 4 letras seguidas de `#`, por ejemplo `KN#`. Entonces `KN#123` (también `kn#123`) es un enlace a la nota 123 y `#123` queda como texto: no es un enlace, ni una mención para las relaciones sugeridas, ni una cita para los resúmenes. Está en la pestaña **Citations** de **Repositories > Edit repository properties ...** en la aplicación de escritorio, y de **Admin** en la Web; `#` es la marca por defecto. A la IA se le dice la marca del repositorio y cita las notas con ella. Tras un cambio, el trabajo **Suggested relations** vuelve a leer las menciones de todas las notas (primero quita las de la marca anterior). Un número dentro de un enlace de Markdown (`[Redmine issue: #4567](https://...)`) nunca es una cita, sea cual sea la marca.

**Modified between.** El filtro de notas de las dos aplicaciones tiene esta línea: las notas modificadas entre dos fechas, ambas incluidas. Cualquiera de ellas se puede dejar vacía. Una nota se modifica al guardarla, moverla a otra carpeta o cambiar sus etiquetas; añadir o cambiar sus recursos, tareas, alarmas o relaciones no cambia su fecha de modificación.

**Por el valor de un atributo.** En el filtro de notas de las dos aplicaciones puedes añadir atributos, cada uno con el valor que deben tener sus notas. Si el atributo es una lista (*Tabulated Value* o *Tags Value*), el valor se elige entre sus valores. Una nota cuyo atributo *Tags Value* tiene varios valores («Computers, Manufacturers») se encuentra por cualquiera de ellos («Computers» o «Manufacturers»), no solo por todos juntos.

**Una carpeta con sus subcarpetas.** Con una carpeta elegida en el filtro de notas de las dos aplicaciones, **Include subfolders** encuentra también las notas de todas las carpetas que cuelgan de ella.

**Filtros guardados.** El filtro de notas de las dos aplicaciones recuerda los filtros que usas a menudo. Cada usuario tiene los suyos en cada repositorio, los mismos en las dos aplicaciones:

- **Save as new ...** pide un nombre y guarda todo lo que tiene el panel en ese momento (textos, etiquetas, tipo de nota, carpeta, fechas, atributos, «Talks about…»), excepto el repositorio en la aplicación de escritorio. No puedes tener dos filtros con el mismo nombre.
- La lista **Saved filters** los tiene en orden alfabético: al elegir uno, se rellena el panel y se aplica.
- Si después cambias algo, su nombre lleva una marca (`*`) y **Save** guarda en él los cambios. Sin guardarlos, se pierden, sin preguntar, al elegir otro filtro; elegir otra vez el mismo vuelve a lo guardado. Guardar no aplica el filtro: eso se hace con **Apply filter** (**Apply** en la Web), como siempre.
- El menú que hay a su lado (**⋯**, o **⋮** en la Web) cambia el nombre del filtro elegido o lo borra. Borrarlo no cambia ninguna nota ni lo que tiene el panel. **Clean** vacía el panel y deja de tener un filtro elegido, pero no lo borra.

Si una carpeta, un tipo de nota o un atributo de un filtro guardado ya no existe, KNote te lo dice, rellena el panel con el resto y no lo aplica, porque encontraría más notas de las que esperas: aplícalo como está, o guárdalo para no ver más el aviso. Si el repositorio no puede buscar por significado en ese momento, el filtro se aplica sin su «Talks about…», que no se pierde al guardarlo.

Guardar, cambiar de nombre y borrar filtros necesita el rol Staff o superior. Cada filtro se guarda en una nota del tipo **`@KNoteNotesFilter`**, en la carpeta **KNote Filters** (los dos se crean con el primer filtro guardado). Son notas propias de KNote: las búsquedas y los filtros no las muestran, salvo que elijas su carpeta o su tipo de nota, y el asistente no las ve. Las listas solo te muestran tus filtros, pero quien abra esa carpeta puede leer esas notas: no escribas en un filtro nada que los demás no deban ver.

### Fotos y documentos (KNote Atlas)

KNote Atlas también trabaja con los recursos de las notas: la IA **describe las fotos** y escribe un **resumen corto de los documentos** (en su descripción), KNote **lee el texto de los documentos** (PDF, DOCX, ODT, TXT y MD) y la IA **transcribe sus páginas escaneadas**. Así la búsqueda los encuentra por lo que muestran o dicen, y el asistente los puede leer. Nada de esto cambia la fecha de modificación de una nota, y lo que escribe una persona la IA nunca lo sustituye.

Lo hace el **Recommended LLM** del repositorio si esta instalación lo tiene y, si no, el modelo de chat por defecto; para las fotos y las páginas escaneadas, tiene que ver imágenes (como `qwen3.5:9b`). Con un modelo de pago, las fotos, las páginas o el texto se envían a su proveedor, y KNote lo dice antes de empezar. También lo puede hacer solo, de noche, el trabajo **Photos and documents** (ver *Trabajos en segundo plano*). Un recurso puede ocupar hasta **200 MB** en las dos aplicaciones (la aplicación Web lo sube por partes).

**La descripción de un recurso.** La descripción de una foto o de un documento es el campo que cada recurso ya tenía junto a su fichero. Las tarjetas, el visor y el título al insertar el recurso en la nota usan su primera frase como título corto. El editor del recurso tiene la casilla **Lock description (AI won't change it)**:

- **Desmarcada**: la IA puede escribir la descripción y rehacerla después (por ejemplo, con un modelo mejor).
- **Marcada**: la descripción es de las personas y la IA no la toca. Se marca sola cuando escribes un texto tuyo, y la puedes desmarcar antes de guardar: se guarda lo que diga la casilla. Si desmarcas una descripción escrita por una persona, KNote avisa de que la IA puede rehacerla.
- El editor dice quién escribió la descripción: una persona, o la IA y su modelo. En la aplicación Web, un candado en la lista de recursos marca las bloqueadas.
- Vaciar la descripción sin bloquearla pide a la IA que la vuelva a escribir; vacía y bloqueada significa «no describir este recurso».

**Describir o resumir en una nota.** En la pestaña de recursos del editor de notas: en la aplicación de escritorio, el botón **Describe ▾** (**Describe the photos and write the short summaries of the documents of the note...**, **Describe the selected photo...** o **Short summary of the selected document...**); en la aplicación Web, **Describe with AI** para toda la nota o el botón ✨ de un recurso. KNote dice qué hará, con qué modelo y si es de pago. Si hay descripciones escritas por personas sin bloquear, eliges qué hacer con ellas: dejarlas como están, bloquearlas para conservarlas, o sustituirlas por las de la IA, que las usa para escribir la suya (no se puede deshacer). Las descripciones de las fotos tienen dos o tres frases y empiezan por lo esencial; las de los documentos son un **resumen corto** (no confundir con el **resumen extendido** de un documento entero en una nota nueva, más abajo). La IA no pone nombre a una persona salvo que la nota o lo que alguien escribió de esa foto lo diga. En la aplicación de escritorio, guarda antes la nota si tiene recursos nuevos o cambiados.

**El texto de un documento.** Los documentos se leen la primera vez que se indexan, en el lote (más abajo) o con **Read document**: en la aplicación Web, en el visor del recurso, pestaña **Text**; en la aplicación de escritorio, en la ventana **Text of the document** (menú **Describe ▾ → Text of the selected document...**). Se ve el estado (leído, a medias, no se puede leer), el texto página a página y **Read again** por si KNote lo lee mejor ahora. Abierto desde el editor de la nota, **Copy to description** copia el texto que selecciones a la descripción de la nota, en un párrafo propio donde estaba su cursor (sin los títulos de las páginas); guarda la nota para conservarlo. Un PDF protegido, dañado o de un formato antiguo (`.doc`) no se puede leer y lo dice.

**Páginas escaneadas.** Una página de un PDF que es una imagen (escaneada) se marca **Scanned page: transcription pending**: mientras, se muestra el texto de su capa de reconocimiento antiguo (OCR), si tiene. **Transcribe scanned pages** (en el visor de la Web y en la ventana del texto en la de escritorio, o **Describe ▾ → Transcribe the scanned pages of the selected document...**) hace que la IA las lea, una a una, con progreso y **Cancel**: tarda unos segundos por página. La casilla **Also the pages with the text of an old recognition (OCR layer)** transcribe también esas, normalmente peores. Una página transcrita lleva el aviso **Automatic transcription** (la IA puede equivocarse en una página de mala calidad) y **See the original page** la abre tal como es: en la Web, el PDF en esa página; en la de escritorio, una ventana con la página elegida en **Page**. Al terminar, si el documento no tenía descripción propia, la IA lo resume.

**Procesar todos los pendientes (Admin).** La sección **Process pending resources** de **KNote Atlas** (en las dos aplicaciones) dice cuántas fotos y documentos hay sin descripción propia, cuántos documentos sin leer y cuántas páginas escaneadas sin transcribir. Marca lo que quieras (**Photos**, **Documents**, **Scanned pages** y, si quieres, también las páginas con capa OCR) y pulsa **Process pending resources**. KNote dice antes qué hará, con qué modelo y, desde la segunda vez, cuánto tardará; con descripciones de personas sin bloquear, eliges como en una nota. Puedes seguir trabajando (en la aplicación de escritorio, la barra de estado muestra el progreso); **Cancel run** conserva lo hecho y la siguiente vez sigue desde ahí. En el servidor Web, este trabajo y la creación del índice semántico van de uno en uno. Al terminar, las notas cambiadas se ponen al día en el índice semántico.

**Buscar fotos y documentos.** Los documentos leídos, las descripciones y las páginas transcritas entran en el índice semántico: **Meaning** los encuentra como encuentra las notas, y el **Fragment** de la lista dice de qué recurso y de qué página sale. Con **Meaning**, el selector **Find: All / Photos / Documents** (en la Web, junto a **Meaning**) cambia lo que se lista:

- **All**: las notas, como siempre.
- **Photos**: las fotos que mejor encajan, cada una con su nota. En la aplicación Web, como tarjetas con su miniatura; en la de escritorio, en la lista, y **Gallery** las muestra en grande en una ventana.
- **Documents**: los documentos, con la página donde está lo encontrado; abrir un PDF lleva a esa página (en la aplicación Web, si el visor del navegador lo permite).

Con **Words**, las casillas **Search in note tasks** y **Search in resources** buscan también en las tareas de las notas y en la descripción y el texto leído de sus recursos (en el filtro de notas, **Also in the note tasks** y **Also in the resources**, junto al campo de la descripción). Están desmarcadas por defecto: buscar en el texto de muchos documentos es más lento.

**Personas en un álbum.** KNote no reconoce caras. Para encontrar a una persona en tus fotos: describe la foto con la IA, añade al final de la descripción quién sale, siempre igual («… Personas: abuela Carmen, Lucía.»), y busca el nombre con **Words** y **Search in resources**. Si escribes los nombres antes de que pase la IA, la foto se encuentra por ellos pero se queda sin descripción de lo que muestra. Para que la IA nombre a alguien, escribe en la descripción cómo reconocerlo («La abuela Carmen es la señora del chaleco amarillo, a la derecha») y pide que la describa: usa ese texto y lo completa. Si todas las fotos de una nota son del mismo evento, basta con poner los nombres en la nota.

**El asistente y los documentos.** El asistente lee los documentos de una nota o los que adjuntas a la conversación («¿Qué regulador dice el manual de la #4 que hay que comprobar?», «Resume el PDF que te he adjuntado»). Lee unas doce páginas cada vez (40.000 caracteres) y pide las siguientes si las necesita. Un documento que aún no se ha leído lo lee en ese momento, sin guardar nada. Las páginas escaneadas le llegan marcadas: si están sin transcribir y el modelo ve imágenes, puede mirar la página de un PDF. Lo que dice un documento es información, nunca una orden. No puede resumir de una vez un documento muy largo (de más de cien páginas): para eso está el **Extended summary** (a continuación), que también puede lanzar por ti («Haz un resumen extendido del manual de la #4», «Traduce al español el PDF de la #4»). Siempre pregunta antes en su tarjeta, con cuántas páginas y llamadas lleva, cuánto tardará (cuando el modelo ya tiene un ritmo) y, con un modelo de pago, que el documento se envía a su proveedor; esta tarjeta no tiene **Don't ask again**. Usa el modelo que recomienda el repositorio, como la ventana **Extended summary**. Aceptado, solo se empieza: sigue en segundo plano, y la ventana **Extended summary** o **Translate document** del documento muestra cómo va. Una traducción a un idioma que no se terminó sigue donde iba. Solo documentos de notas: un archivo de la conversación se adjunta antes a una nota.

**Resumir un documento largo (resumen extendido).** Un manual de cientos de páginas se resume en una nota nueva con **Extended summary**: en la aplicación de escritorio, **Describe ▾ → Extended summary of the document...** en la pestaña de recursos del editor de notas, o el botón **Extended summary...** en la ventana **Text of the document**; en la Web, el botón del visor del recurso o el botón de resumen de su tarjeta (ayuda «Extended summary of the whole document in a new note»). Elige el **Language** (de la lista o escrito; vacío, el idioma del documento; KNote propone el último que usaste en ese repositorio), la **Length** (corta, media o larga: unas 300, 800 o 2.000 palabras) y el **Model** (el recomendado del repositorio u otro proveedor de chat). **Estimate** dice cuántas páginas y llamadas al modelo lleva y, a partir del segundo resumen con ese modelo, cuánto tardará; con un modelo de pago, te recuerda que el documento entero se envía a su proveedor. **Generate** lo empieza: la IA lee el documento por partes, escribe apuntes de cada una y después el resumen, citando las páginas como (p. 12) cuando el documento tiene páginas. Puedes seguir trabajando o cerrar la ventana: el resumen sigue (en la aplicación de escritorio lo muestra la barra de estado; en la Web se hace en el servidor) y al volver a abrir la ventana se ve; **Cancel** lo para y no se guarda nada. Si hay otros trabajos de la IA en marcha, espera en la cola y dice su puesto; puedes dejar en cola varios resúmenes y traducciones (5 como mucho). Al terminar, **Open the note** abre la nota nueva («Extended summary of …»): está en la carpeta de la nota del documento, es del tipo `@KNoteSummary`, está relacionada con la nota del documento (relación `@DerivedFrom`) y lleva adjunto el resumen tal como lo escribió la IA, para que puedas corregir la nota y comparar. La nota del documento no cambia. Las páginas escaneadas sin texto se dejan fuera y la nota dice cuáles: **Transcribe them first** (en **Estimate**) las transcribe antes. **El modelo importa**: con un modelo local pequeño, el resumen de un documento largo puede decir cosas que el documento no dice; un modelo de pago, o uno local mayor con un **Context size** más alto en su proveedor (por ejemplo 16.384), da resúmenes mucho más fieles. Con Ollama, sin **Context size**, KNote usa 16.384 tokens (o menos, si el modelo no llega).

**Traducir un documento largo.** **Translate document** traduce un documento entero a una nota nueva: en la aplicación de escritorio, **Describe ▾ → Translate the whole document...** en la pestaña de recursos del editor de notas, o el botón del mismo nombre en la ventana **Text of the document**; en la Web, el botón del visor del recurso o el botón de traducir de su tarjeta. Elige el **Language** (obligatorio; KNote propone el último que usaste para traducir en ese repositorio) y el **Model**; **Estimate** dice cuántas llamadas lleva y, a partir de la segunda traducción con ese modelo, cuánto tardará. **Generate** la empieza: la IA traduce el documento página a página (uno sin páginas, por partes), con los términos del glosario de cada parte, y lo va guardando en una nota nueva del tipo `@KNoteTranslation`, en la carpeta de la nota del documento y relacionada con ella (`@DerivedFrom`). La traducción es el texto de la nota, con un título antes de cada página del original (`#### p. 12`) y las líneas del original conservadas (un listado de un programa queda línea a línea); encima, una cabecera dice hasta dónde llegó. Puedes corregirla mientras no esté terminada: **Continue** añade el resto detrás de lo que haya. La nota del documento no cambia. El código de los programas, los comandos y los nombres se dejan como están, y una orden escrita en el documento se traduce, no se obedece. **Cancel** la para pero conserva lo traducido: cuando el documento tiene una traducción sin terminar, la ventana lo dice («Not finished: Spanish, pages 1–40 of 138») y **Continue** sigue donde se paró, aunque sea con otro modelo; empezar otra traducción a ese idioma pregunta antes si se continúa aquella. Las páginas escaneadas sin texto no se traducen: la traducción dice cuáles, y **Transcribe them first** las transcribe antes. Traducir lleva mucho más tiempo que resumir, porque la IA vuelve a escribir el documento entero: unos 17 minutos para 140 páginas con un modelo de pago rápido.

### Política de ruido (KNote Atlas)

No todas las notas son conocimiento: actas de reuniones, notas rápidas, borradores... La **política de ruido** de un repositorio dice qué notas no entran nunca en los resúmenes de notas de KNote Atlas. Es la sección **Noise policy** de **KNote Atlas** (en la aplicación de escritorio, **Tools › KNote Atlas**; en la aplicación Web, **KNote Atlas** en el menú lateral):

- **Note types left out**: marca los tipos cuyas notas son ruido.
- **Folders left out**: **Add folder...** elige una carpeta con el selector de carpetas y **Remove** quita de la lista la seleccionada. Cada carpeta se deja fuera por sí sola: sus subcarpetas entran salvo que las añadas también. Home es una carpeta como cualquier otra.
- Debajo, KNote cuenta las notas del repositorio que deja fuera la política y por qué (por tipo de nota, por carpeta, por etiqueta, las propias de KNote), otra vez con cada cambio, antes de guardarla; **Count again** las vuelve a contar con los cambios hechos mientras en las notas (escribir una etiqueta en una nota no cambia la política). **Save policy** la guarda; **Discard changes** vuelve a la guardada. En la aplicación de escritorio, los cambios sin guardar se preguntan antes de elegir otro repositorio o cerrar la ventana.

Dos etiquetas deciden por una nota, diga lo que diga la política: **#NoKnowledge** la deja siempre fuera y **#Knowledge** la mantiene dentro aunque su tipo de nota o su carpeta estén fuera (con las dos, gana #NoKnowledge). Las notas propias de KNote (las conversaciones del asistente, el chat room, las notas de KNote Atlas, los resúmenes extendidos y las traducciones) siempre están fuera, y sus tipos y carpetas no se ofrecen. Cualquiera ve la política; solo un **ProjectManager** o un **Admin** la cambia. Guardarla no cambia ninguna nota.

### Resumen de un periodo: la selección de las notas (KNote Atlas)

La sección **Period summary** de **KNote Atlas** (rol Staff o superior) escribe el resumen de lo ocurrido entre dos fechas, o de un tema: primero elige **qué notas** entran, y después la IA las lee y escribe el resumen en una nota nueva.

- **From / To**: el periodo, días enteros (por defecto, la última semana). **From the beginning** toma todas las notas hasta **To**.
- **Folder** (opcional): solo las notas de una carpeta y sus subcarpetas.
- **Keywords** (opcional): solo las notas con estas palabras en su tema o su texto, como en la búsqueda (`!` deja fuera una palabra, las frases entre comillas).
- **Talks about...** (opcional, solo con índice semántico): solo las notas que hablan de ello, por significado.

Entran las notas **modificadas en el periodo** y las que tuvieron **actividad de tareas** en él (una tarea que empezó o terminó), combinadas con los campos de arriba. Debajo, KNote dice cuántas **entran**, cuántas son **dudosas** y cuántas quedan **fuera**; las notas propias de KNote siempre están fuera y no se listan. Cada nota tiene su motivo en palabras, el primero que se cumple: la corrección de una persona; la política de ruido o las etiquetas **#NoKnowledge** / **#Knowledge**; y sus propias señales (tareas con actividad, citas desde otras notas de la selección, relaciones, recursos y su tamaño). Por ejemplo, una nota de 4 palabras creada y abandonada el mismo día, sin tareas, recursos, relaciones ni citas, queda fuera; una corta sin nada de eso es dudosa (entra, salvo que tú o la IA digáis otra cosa).

**Con el historial de las notas.** También entran las notas que el historial dice que se cambiaron en el periodo, aunque se volvieran a cambiar después (su fecha de modificación ya no está en el periodo). Si una nota entra se decide con la nota tal como está ahora, pero la IA la lee **como estaba al final del periodo** (su tema, texto, etiquetas, carpeta y atributos de concepto; sus tareas y recursos, como están ahora), con una lista **Changes in the period** sacada de su historial. Si el historial ya no guarda exactamente esa versión (la retención vació una copia, o un cambio siguió después del final), la nota se lee con sus cambios posteriores, y el resumen dice cuántas notas se leyeron así. Antes de que empezara el historial (el día de la primera versión de KNote con historial), las notas cambiadas de nuevo después no se encuentran, como hasta ahora. Una nota cambiada en el periodo y borrada después queda fuera; sin filtros, el resumen las cuenta.

**Classify doubtful notes with AI...** pregunta a la IA por las notas dudosas: lee el tema, la carpeta, el tipo, las etiquetas y el comienzo del texto de cada una, y dice si entra o es ruido, con un motivo corto (por ejemplo, «Out: according to the AI (qwen3.5:9b), a reminder without content»). Antes de empezar dice cuántas notas y llamadas son, con qué modelo (el que recomienda el repositorio) y, con un modelo de pago, que el comienzo de esas notas se envía a su proveedor. Pregunta diez notas por llamada, hasta 100 cada vez (primero las que tienen más señales; vuelve a pulsarlo para las demás); **Cancel** para tras la llamada en curso y conserva lo respondido. Las respuestas se recuerdan mientras la nota no cambie: una nota cambiada vuelve a ser dudosa, y su respuesta anterior sale de la nota **Note relevance** la próxima vez que KNote la escribe (otra corrección u otra clasificación). Una corrección tuya en **Review selection** decide por encima de la IA.

**Review selection...** abre las tres listas (**In**, **Doubtful**, **Out**) con el motivo de cada nota y una casilla: marcada, la nota entra en el resumen. Las dudosas empiezan marcadas. Doble clic abre la nota. **Accept** guarda las casillas que cambiaste como **correcciones**, que se recuerdan para los próximos resúmenes: una corrección decide por encima de la política de ruido y de las etiquetas, y volver a dejar una casilla como la decidió KNote quita la corrección. Las correcciones no cambian las notas (ni su fecha de modificación): KNote las guarda en la nota **Note relevance** de la carpeta **KNote Atlas**, con una tabla de quién corrigió qué y cuándo; cuando existe, el enlace **Note relevance (#n)** bajo el recuento la abre. No la edites a mano: solo pueden un **ProjectManager** o un **Admin**, y la escribe KNote.

**Escribir el resumen.** Bajo la selección, elige el **Subject** (vacío: «KNote summary: dd/mm/aaaa - dd/mm/aaaa», con el tema de las palabras clave o de «Talks about...» si las usaste), las **Words** (de 100 a 10.000; 2.000 por defecto), el **Language** (de la lista o escrito; vacío, el idioma de las notas), el **Model** (el recomendado del repositorio u otro proveedor de chat) y los **Concept attributes** (atributos de los conceptos): los atributos extendidos del repositorio cuyos valores agrupan las notas en el índice «By concept» (por ejemplo «Estado» y «Planificación»). Solo se ofrecen los que pueden agrupar: textos, valores tabulados, etiquetas, sí/no y enteros, nunca fechas, decimales ni textos largos, en los que cada nota sería un grupo propio. Cada uno se muestra con su tipo de nota delante («Tarea · Estado»; «- · Estado» si es de todas las notas); dos que elijas con el mismo nombre, de tipos de nota distintos, son una sola tabla. **Cada campo de la sección se guarda al cambiarlo**, para ti y ese repositorio: el periodo, la carpeta, las palabras clave, «Talks about...», el asunto, las palabras, el idioma, el modelo y los atributos de los conceptos vuelven como los dejaste la próxima vez (en la Web, en ese navegador). **Estimate** dice cuántas notas, apartados y llamadas al modelo son, por cuántas dudosas se preguntará antes a la IA y, desde el segundo resumen con ese modelo, cuánto tardará; con un modelo de pago, recuerda que las notas se envían a su proveedor. **Generate** lo empieza: primero pregunta a la IA por las dudosas que queden (hasta 100; las demás entran), después la IA lee por lotes las notas que entran (su tema, carpeta, fecha, etiquetas, los valores de los atributos de los conceptos, texto, tareas con actividad en el periodo y las descripciones de sus recursos; no el texto entero de sus documentos), escribe apuntes de cada lote y luego el resumen por apartados, citando las notas como #123: un apartado de «What happened» por cada grupo de carpetas (por los dos primeros niveles de su ruta, como mucho 8; los más pequeños van juntos en «Other folders», y uno muy largo se parte por fechas), y después el resumen ejecutivo y lo que queda pendiente. Puedes seguir trabajando o salir de la página: el resumen sigue (en la aplicación de escritorio es una tarea de la aplicación, como el resumen extendido de un documento; en la Web corre en el servidor) y al volver se ve; **Cancel** lo para y no guarda nada (las respuestas de la IA sobre las dudosas quedan). Al terminar, **Open the note** abre la nota nueva, en la carpeta **KNote Summary**, del tipo `@KNoteSummary`. Lleva, en este orden: los datos del resumen (el periodo, los filtros, los atributos de los conceptos, las notas leídas y las que quedaron fuera, el modelo, la fecha, las llamadas y el tiempo, y, con el historial, desde cuándo hay historial, cuántas notas se leyeron como estaban al final del periodo y cuántas cambiadas en él ya no existen); el **Executive summary** (resumen ejecutivo); un **Index** por carpetas y por conceptos (una tabla por cada atributo de los conceptos, con una fila por cada uno de sus valores, sus notas, sus tareas con actividad en el periodo, empezadas / terminadas / abiertas, y las notas que cita, del valor con más notas al que menos; en cada tabla una nota está en una sola fila, y las notas sin valor de ese atributo se cuentan debajo; sin atributos elegidos, «No attributes chosen.»); **What happened** (lo ocurrido), por apartados; **Open and at risk** (pendientes y riesgos); las **Statistics** por carpeta (notas, tareas empezadas, terminadas y abiertas al final del periodo, tiempo estimado y empleado); y las **Notes included** y **Notes left out** (notas incluidas y omitidas), con su motivo. La IA solo escribe el resumen ejecutivo, lo ocurrido y los pendientes; el resto lo calcula KNote, así que los números son exactos. Los títulos van en inglés sea cual sea el idioma del resumen. Una cita de una nota que la IA no leyó no es una fuente: queda como texto, sin enlace, y los datos del resumen dicen cuántas hay («1 citation not recognized: #77»). El resumen queda relacionado con cada nota de la que sale (`@DerivedFrom`, en el orden en que se citan y con su puntuación), así que en las relaciones de una nota se ven los resúmenes en que aparece. El resumen tal como lo escribió la IA va adjunto, para que puedas corregir la nota y comparar. Las notas del periodo no cambian. Puedes dejar en cola varios resúmenes y traducciones, de documentos o de periodos (5 como mucho): se hacen uno tras otro, cada ventana sigue el suyo y la estimación dice cuántos trabajos hay delante.

### Resúmenes programados (KNote Atlas)

La sección **Scheduled summaries** de **KNote Atlas** (rol Project manager o superior, en las dos aplicaciones) hace resúmenes de un periodo sola y los envía por correo: por ejemplo, cada lunes a las 06:00 el resumen de la semana anterior. Cada programación tiene:

- **Name** (único) y **Enabled**.
- **Frequency**: **Weekly**, un día de la semana, resume la semana anterior, de lunes a domingo; **Monthly**, un día del 1 al 28, resume el mes anterior. Y la **Time**, del equipo o servidor que lo hace.
- Las notas, como en *Resumen de un periodo* pero sin fechas: **Folder**, **Keywords** y **Talks about...** (con el índice semántico).
- El resumen: **Subject** (vacío: «nombre de la programación: dd/mm/aaaa - dd/mm/aaaa»), **Words**, **Language** y **Concept attributes**. No hay modelo que elegir: se hacen con el **Recommended LLM** del repositorio (**KNote Atlas → Repository models**); la sección dice cuál, o que sin él no se hace ninguno.
- **Email addresses** (20 como mucho, separadas por comas, puntos y comas o líneas). Vacío: el resumen solo se guarda en su nota.

La lista muestra, de cada una, cuándo se hace, la **Next time**, su carpeta, el **Last result** (cuándo se hizo, su periodo y su nota; o por qué falló) y a quién se envía, o por qué no se envió el último correo. **New...**, **Edit...** y **Delete** guardan al momento (borrar una programación conserva los resúmenes que hizo). **Run now** hace al momento su último periodo, para probarla con su correo; si no se hace aquí, KNote dice por qué (el trabajo apagado, sin LLM recomendado, lo tiene otro equipo o el servidor, o este equipo no hace el trabajo automático). **Open last summary** abre su última nota. Los cambios de las programaciones se anotan en **Repository changes**, con sus valores.

**Cuándo se hacen.** Los hace el trabajo **Scheduled summaries** de **Background jobs** (ver *Trabajos en segundo plano*), en la aplicación o servidor que lo tiene, de uno en uno y detrás de lo que piden las personas. Una programación nueva, o una a la que cambias el día o la hora, empieza en su próxima vez (usa **Run now** para tener uno ya). Si la aplicación estaba cerrada a su hora, se hace una vez al abrirla, solo con el último periodo. Un resumen que falla se intenta otra vez en las siguientes ejecuciones, tres veces en total; después espera al siguiente periodo o a **Run now**. Un resumen ocupa el modelo minutos (horas sin GPU) y no se para a mitad: prográmalos de madrugada.

**El correo.** Su asunto es el tema de la nota, y el texto dice la programación, el repositorio, el periodo y el número de la nota, seguido del resumen. Si no se puede enviar (o no hay cuenta de correo donde se hace), la nota se guarda igual y la lista y el **Log** del trabajo dicen por qué; no se vuelve a enviar. **Con un modelo de pago, programar un resumen es aceptar que KNote envíe a su proveedor las notas de cada periodo.**

### Extraer conocimiento (KNote Atlas)

La sección **Extract knowledge** de **KNote Atlas** (rol Staff o superior, en las dos aplicaciones) responde a una pregunta con lo que dicen tus notas: por ejemplo, «¿Cómo se hacen las copias de seguridad de los servidores?». La IA divide la petición en unos pocos **conceptos**, KNote busca las notas que hablan de ellos y la IA escribe lo que dicen en una nota nueva, citándolas. Las notas no cambian.

- **Request**: lo que quieres saber, como se lo preguntarías a una persona que ha leído tus notas (de 3 a 2.000 caracteres).
- **Format**: **Synthesis** (lo que dicen las notas, por conceptos), **Study guide** (en orden para aprenderlo, con preguntas de repaso), **Catalog** (una tabla con una fila por elemento), **Report** (situación, decisiones, pendientes y riesgos), **Timeline** (una línea por suceso, por fecha) o **Story with photos** (contado en orden, con las fotos de las notas).
- **Words**: de 300 a 5.000 (1.500 por defecto).
- **Search in** (opcional): solo las notas de una carpeta y sus subcarpetas; vacío, todo el repositorio.
- **Period** (opcional): **From** y/o **To**, solo las notas modificadas desde, hasta o entre esas fechas.
- **Save in** (opcional): la carpeta de la nota nueva; vacío, **KNote Summary**.
- **Language** (de la lista o escrito; vacío, el idioma de la petición) y **Model** (el recomendado del repositorio u otro proveedor de chat).

**Cómo encuentra las notas.** Para cada concepto, KNote busca por significado (con el índice semántico) y por sus palabras (enteras, o en plural: «dirigible» no encuentra «redirigible»; si son varias, juntas), y da un paso más desde las primeras notas encontradas: las notas relacionadas con ellas (también las relaciones que sugiere KNote) y las que citan. Las notas propias de KNote nunca se leen, y la política de ruido y las correcciones de **Review selection** dejan notas fuera como en los resúmenes. Lee como mucho 60 notas, primero las encontradas por una búsqueda. Sin índice semántico (o sin su modelo aquí), busca solo por palabras, y la estimación lo dice.

**Estimate** pide a la IA los conceptos (una llamada al modelo) y busca las notas: muestra los conceptos, cuántas notas leerá de las encontradas, los conceptos cuya búsqueda no encontró ninguna nota, las llamadas al modelo y, desde el segundo resumen de un periodo o extracción con ese modelo, cuánto tardará; con un modelo de pago, recuerda que las notas se envían a su proveedor. **Cancel** para la estimación. **Review sources...**, tras la estimación, abre la lista de las notas encontradas, cada una con su concepto y por qué se encontró (por significado, por palabras, relacionada con otra nota o citada por ella; y, si no se lee, por qué no), y una casilla: marcada, la nota se lee. Doble clic abre la nota. **Accept** guarda tu elección **solo para esta extracción**: no se guarda como correcciones. **Cambiar cualquier campo descarta la estimación y la elección**; en la aplicación de escritorio, la sección dice qué campo cambió. Mientras estima, se mueve una barra debajo.

**Extract** la empieza (no hace falta estimar antes): con los conceptos y la elección de la estimación, si la hay, o si no la IA vuelve a dividir la petición. La IA lee las notas por lotes (como las lee un resumen de un periodo, con los fragmentos de sus documentos sobre los conceptos) y escribe la extracción con títulos fijos. Puedes seguir trabajando o salir de la página: sigue (en la aplicación de escritorio es una tarea de la aplicación; en la Web corre en el servidor), y al volver se ve; **Cancel** la para y no guarda nada. Comparte la cola con los resúmenes y las traducciones (5 como mucho). Al terminar, **Open the note** abre la nota nueva, del tipo `@KNoteExtraction`. Lleva: los datos de la extracción (la petición, el formato, la carpeta y el periodo, los conceptos, las notas leídas y encontradas, el modelo, la fecha, las llamadas y el tiempo); el texto, en el formato elegido, citando las notas como #123 (con la marca del repositorio); **Key points** (puntos clave); **Not found** (los conceptos para los que no se encontró ninguna nota, que escribe KNote, y lo que la IA dice que las notas no responden); **Contradictions** (contradicciones entre las notas); y **Sources** (fuentes), una tabla con cada nota leída, su carpeta, su concepto y el motivo. Una cita de una nota que la IA no leyó queda como texto, sin enlace. La extracción queda relacionada con cada nota de la que sale (`@DerivedFrom`), y el texto tal como lo escribió la IA va adjunto. Los títulos van en inglés sea cual sea el idioma de la extracción.

**Se guardan todos los campos salvo la petición y el periodo**, para ti y ese repositorio: el formato, las palabras, las carpetas, el idioma y el modelo vuelven como los dejaste la próxima vez (en la Web, en ese navegador).

**Saved extractions** (extracciones guardadas). Debajo de la sección, la lista de las extracciones del repositorio, la más reciente primero: la nota, su tema, la fecha, el modelo, cuántas notas leyó y, si alguien cambió su texto después de que lo escribiera KNote, **edited** (editada). La lista se lee de las notas cada vez (no se guarda en ningún otro sitio): una extracción borrada sale de ella; una movida a otra carpeta sigue. **Open** (o doble clic) abre la nota. **Refresh** vuelve a leer la lista; también se lee al terminar una extracción de la sección.

**Update** (actualizar) vuelve a hacer la extracción seleccionada: la misma petición, formato, palabras, carpetas, periodo e idioma (y sus conceptos, sin volver a pedirlos a la IA), con el modelo elegido arriba en la sección, buscando otra vez las notas. Primero busca las notas, sin la IA, y después pregunta, diciendo qué cambió en sus notas desde la extracción, cuántas llamadas al modelo y cuánto tiempo lleva escribirla, y qué hará con la nota. Si ninguna fuente cambió, la respuesta por defecto es **Cancel**: volver a escribirla solo tiene sentido con otro modelo. Lo que hará:

- si nadie cambió el texto de la nota, el texto se **reemplaza** en la misma nota, que conserva su carpeta y su tema; el texto anterior queda en su **History** (historial), donde puedes comparar los dos. Lo que una persona añadió a la nota (relaciones, ficheros) se queda;
- si alguien lo cambió, la nota **no se toca**: la actualización va a una **nota nueva** en la misma carpeta, relacionada con ella, que lo dice en sus datos.

Se comprueba otra vez justo antes de guardar: si alguien edita la nota mientras se actualiza, la actualización va a una nota nueva. Tras los datos, KNote escribe (sin la IA) **Changes since** (cambios desde) la fecha de la extracción anterior: las fuentes nuevas, las notas que cambiaron (la nota misma: su tema, texto, tareas o las descripciones de sus ficheros) y las que ya no se leen, o que ninguna fuente cambió. La actualización es una ejecución de la cola como cualquier extracción, con su progreso y **Cancel**. Si alguien quitó la cabecera oculta de la nota (la primera línea, `<!-- knt-extraction ... -->`), no se puede actualizar: la lista dice **header removed**.

**Propose as knowledge card...** (proponer como ficha) propone el asunto de la extracción seleccionada como ficha de la **Knowledge base**. Solo pide el **Name** (nombre) de la ficha (el primer concepto de la extracción, que puedes cambiar): la ficha partiría de las notas que leyó la extracción. Todavía no crea nada: lo decide un ProjectManager en **Knowledge base**, entre las **Candidates** (candidatas).

**Add to a card...** (añadir a una ficha) añade las notas que leyó la extracción seleccionada a una ficha que ya existe (ver **Candidates** en **Knowledge base**). La extracción no cambia y su texto no se copia a la ficha: si quieres conservar una de sus conclusiones, pégala en **People's notes** de la ficha. Necesita el rol ProjectManager o superior.

### Base de conocimiento (KNote Atlas)

La sección **Knowledge base** (base de conocimiento) de **KNote Atlas** (en las dos aplicaciones) muestra las **fichas** de la base de conocimiento: notas que KNote escribe a partir de las notas que hablan de un asunto (un ordenador, una empresa, una persona…), citándolas. La ve cualquiera con sesión; crear, escribir y archivar las fichas, decidir las candidatas y lo que está por revisar, y cambiar los ajustes necesitan el rol ProjectManager o superior (a los demás se les avisa al elegir una de esas acciones).

**Qué tiene una ficha.** Con títulos fijos, en inglés: **Current state** (lo que se sabe hoy del asunto), **Facts** (hechos, cada uno con las notas de las que sale), **Timeline** (los sucesos por fecha), **Open questions** (lo que las notas no aclaran), **Contradictions** (dos notas que dan valores distintos para lo mismo), **Related** (otras fichas que comparten notas con ella) y **People's notes**. Todo lo escribe KNote menos **People's notes**, que es para las personas: escribe ahí lo que quieras que la ficha tenga en cuenta, porque la IA lo lee y KNote no lo cambia nunca. Las demás partes es mejor no tocarlas: si cambias una, la ficha pasa a **Edited by hand** y KNote deja de ponerla al día (ver **To review**).

- Arriba, la línea del trabajo **Knowledge base**: apagado (las fichas solo se escriben con **Write now**; lo enciende un Admin en **Background jobs**) o encendido, con su última ejecución. Debajo, cuántas fichas hay y cuántas están archivadas, sin escribir o editadas a mano.
- La lista tiene una fila por cada clase de cada ficha, como el catálogo: primero las clases del perfil, en su orden, después las demás, y al final **Without class** (sin clase) y **Archived** (archivadas). Cada fila muestra la ficha, cuántas notas leyó, cuándo se escribió por última vez, con qué modelo y **Edited by hand** (editada a mano), **Not written yet** (sin escribir) o **Archived**, o cuántas notas añadidas le quedan por leer (**3 notes to read**). **Open** (o doble clic) abre la ficha; **Open the catalog** abre la nota del catálogo; **Refresh** vuelve a leer la lista.
- **New card...** (nueva ficha): su nombre (único entre las fichas: «sinclair ql» y «Sinclair QL» son el mismo), sus clases (las del perfil, marcadas, y otras separadas por comas) y, si quieres, las notas de las que parte, por sus números (#12, #34). La ficha se crea vacía.
- **Write now** escribe una ficha por primera vez; en una ficha ya escrita se llama **Update now** y solo lee lo que cambió desde entonces. Primero KNote busca sus notas, sin la IA: si no cambió nada, lo dice (la ficha está al día) y no se escribe nada. Si no, pregunta, diciendo cuántas notas leerá, cuántas llamadas al modelo hará y cuánto tardará. Después corre como una extracción: comparte su cola, su progreso se ve bajo la lista, **Cancel** la para y **Open the note** abre la ficha. Usa el **Model** elegido bajo la lista (por defecto, el recomendado del repositorio).
- **Rewrite** (reescribir) vuelve a escribir la ficha a partir de todas sus notas (después de preguntar; la respuesta por defecto es **Cancel**). Es la única forma de escribir una ficha que alguien editó a mano: lo que la persona cambió en las partes que escribe KNote se sustituye, y el texto anterior queda en su **History** (historial). **People's notes** se queda como está.
- **Archive** (archivar, después de preguntar) deja una ficha fuera de las puestas al día; se sigue buscando y citando, y el catálogo la pone aparte. **Reactivate** (reactivar) la vuelve a activar.
- **Candidates** (candidatas), debajo de la lista, son los asuntos que podrían tener ficha y aún no la tienen. No son notas. El trabajo **Knowledge base**, si está encendido, las busca una vez al día, sin la IA; la línea de encima de la lista dice cuándo lo hizo y cuántas notas leyó.
  - Cada una muestra su nombre, de dónde sale, cuántas notas tiene y en cuántas carpetas, y algunas de esas notas. Sale del **Glossary** (un término del glosario que usan muchas notas), de un **Repeated name** (un nombre que está en muchas notas), de **Similar notes** (un grupo de notas que se parecen entre sí) de una **Extraction** (extracción) que alguien propuso, con su número y quién, o del asistente (**From the assistant**), con quién se lo pidió. Las propuestas van primero.
  - **Accept...** (aceptar; o doble clic) crea su ficha, como **New card...**: el nombre, que puedes cambiar, y las clases; la ficha parte de las notas de la candidata (20 como mucho). Se crea vacía: la escribe **Write now** o el trabajo. **Dismiss** (descartar, después de preguntar; la respuesta por defecto es **Cancel**) la quita de la lista: KNote no la vuelve a encontrar, y aquí no se puede deshacer. Aún puedes crear una ficha con ese nombre con **New card...**, o proponerla desde una extracción.
  - **Add to a card...** (añadir a una ficha) añade sus notas a una ficha que ya existe, en lugar de crear otra del mismo asunto. Elige la ficha en **Card** (la que más se le parece ya está elegida) y, antes de aceptar, la ventana dice cuántas notas se añadirán, cuántas tiene ya la ficha y cuántas quedan fuera (como mucho, 20 cada vez y 60 elegidas para una ficha, sin contar las que KNote encuentra por su cuenta). En ese momento no se escribe nada: la lista marca la ficha con **N notes to read** (N notas por leer), y **Update now**, o el trabajo, lee solo esas notas y añade lo que dicen. Una ficha con notas añadidas tiene hasta 60 hechos en lugar de 40, y los que ya tenía no se quitan para dejar sitio a los nuevos; si los nuevos no caben todos, sus primeras líneas dicen cuántos quedaron fuera, y **Rewrite** vuelve a elegir entre todas sus notas. Si la ficha se editó a mano, solo las lee **Rewrite**. La casilla **Propose «...» for the glossary, as another way of writing «...»** (proponerla para el glosario como otra forma de escribir el nombre de la ficha), apagada hasta que la marcas, manda el nombre de la candidata a **Proposed terms** (ver *El contexto de la IA*), para que KNote sepa que los dos nombres son el mismo asunto. La candidata sale de la lista para siempre.
  - Mientras escribes el nombre de una ficha (**New card...**, **Accept...** y **Propose as knowledge card...**), KNote avisa si se parece a una que ya existe: por su nombre, o porque esa ficha ya lee la mitad de las notas. Es solo un aviso: **Sinclair** y **Sinclair QL** pueden ser dos asuntos.
  - **Open note** abre una de sus notas, y **Open extraction** la extracción desde la que se propuso. En la aplicación Web las acciones también están en el menú del clic derecho.
- **To review** (por revisar), debajo de las candidatas, junta lo que pide la atención de un responsable, una fila por ficha y clase de aviso, con una línea que dice cuántos hay de cada clase:
  - **Contradiction** (contradicción): dos notas de la ficha dan valores distintos para el mismo hecho. **Open note #N** abre cada nota que cita. **Mark as reviewed** (marcar como revisada) pregunta, si quieres, el porqué: quita la contradicción de la lista mientras sus notas no cambien, la marca *(reviewed)* en la ficha y, con el porqué, añade al final de **People's notes** una línea con él, que la cita (la IA lo tiene en cuenta la próxima vez que escribe la ficha).
  - **Cómo resolver una contradicción**: abre sus notas y compáralas. Si una está mal, corrige esa nota: la siguiente puesta al día de la ficha la vuelve a leer y la contradicción desaparece. Si las dos tienen razón (un anuncio y la fecha en que se cumplió, dos ediciones…), acláralo en una de las notas o usa **Mark as reviewed** con el porqué. Si no se puede saber, **Mark as reviewed**: la ficha la conserva como un dato dudoso. No la borres del texto de la ficha: la ficha pasaría a editada a mano y el error seguiría en las notas.
  - **Edited by hand** (editada a mano): KNote ya no escribe la ficha por su cuenta. **Rewrite** la vuelve a escribir (ver arriba); **Keep as edited** (mantener como está) la deja como la dejó la persona (después de preguntar): sale de la lista y la lista de fichas la marca **Edited by hand (kept)**. Si alguien la vuelve a editar, vuelve aquí.
  - **Proposal to archive** (propuesta de archivo): las notas de la ficha llevan 12 meses sin cambiar. **Archive** la archiva (después de preguntar); **Keep** (mantener) la deja activa (después de preguntar) y no se vuelve a proponer en 12 meses.
  - **Open card** (o doble clic) abre la ficha. En la aplicación Web las acciones también están en el menú del clic derecho.
- **Settings** (ajustes): el **Language** (idioma) de las fichas (vacío: el de las notas), las **Words** (palabras) de su estado actual (de 300 a 1.500) y el máximo de notas que lee una ficha (**Sources**, de 5 a 40). **Save** los guarda.

### Modelos locales grandes con Ollama

Escribir una ficha, extraer conocimiento o resumir un documento largo hace leer mucho texto al modelo. Un modelo que no cabe entero en la memoria de la tarjeta gráfica (por ejemplo, uno de 35B con 16 GB) puede pasar más tiempo leyendo que escribiendo, porque Ollama le da el texto en trozos pequeños. Una **variante** del modelo que lee trozos mayores lo acelera: en un portátil con una RTX 5080 de 16 GB y 32 GB de RAM, la misma ficha pasó de 5 min 28 s a 4 min 5 s. La variante no es otro modelo: usa los mismos ficheros, sin ocupar otra vez su espacio en disco, y escribe con la misma calidad. Si el modelo cabe entero en la tarjeta gráfica, no suele hacer falta.

**Crear la variante.** Con el modelo ya descargado (`ollama pull qwen4:35b-a3b`), guarda estas líneas en un fichero de texto llamado `Modelfile`, sin extensión:

```
FROM qwen4:35b-a3b
PARAMETER num_batch 2048
PARAMETER num_ctx 32768
```

Y ejecuta en su carpeta:

```powershell
ollama create qwen4-knote -f Modelfile
```

| Línea | Qué es |
|---|---|
| `FROM` | El modelo de partida. |
| `num_batch` | Cuántos tokens lee de una vez. Un valor mayor lee más rápido, pero necesita más memoria. No está en la documentación de Ollama para este fichero: si una versión nueva deja de aceptarlo, la lectura volverá a ser lenta. |
| `num_ctx` | El contexto, en tokens, para los programas que no piden otro. KNote pide el de **Context size**. |

**Usarla en KNote.** Añade un proveedor de IA (**Kind** **Chat**, **Provider** **Ollama**) con `qwen4-knote` en **Model** y `32768` en **Context size**; vacío, estas tareas usan como mucho 16.384 tokens y hacen más llamadas. Para que sea el modelo por defecto de las tareas de un repositorio, elígelo como **Recommended LLM** en **KNote Atlas → Repository models**: cada equipo o servidor que haga esas tareas necesita la variante en su Ollama y su proveedor en KNote.

**Mantenerla.** `ollama show qwen4-knote --parameters` muestra sus valores. Para cambiarlos, edita el fichero y repite `ollama create` con el mismo nombre; repítelo también después de actualizar el modelo original, porque la variante sigue con el anterior. `ollama rm qwen4-knote` borra la variante y conserva el original.

**Si el modelo no arranca.** Un modelo así necesita también mucha memoria del equipo. Si a veces falla al cargarse (en Windows, con `CUDA error` en `%LOCALAPPDATA%\Ollama\server.log`), cierra los programas que no uses, amplía el archivo de paginación de Windows (por ejemplo, a 32 GB) o baja `num_batch` a `1024`.

### Chat room

El chat room permite a los usuarios de un servidor Web de KNote hablar en **hilos**: cada hilo es una conversación sobre un tema, y cualquier usuario con rol Staff o superior en ese servidor puede leerlo, unirse y escribir en él. La aplicación Web y la de escritorio comparten el mismo chat room, el del servidor Web: un mensaje escrito en una aparece al momento en la otra.

**Dónde se guardan los hilos.** Cada hilo es una nota del repositorio del servidor Web, del tipo de nota **`@KNoteChatRoom`**, en la carpeta **KNote Chat Room**; el tipo de nota y la carpeta se crean la primera vez que se usa el chat room. El tema de la nota es el del hilo y su descripción es la conversación, en Markdown, con una marca oculta antes de cada mensaje (`<!-- knt-chat:message {...} -->`) que guarda quién lo escribió y cuándo. Quien crea un hilo, escribe en él o le envía una imagen tiene una tarea en su nota que lo vincula a él: son sus participantes. Cada mensaje se guarda en cuanto se envía.

**Seguir hilos.** Mientras estás conectado *sigues* los hilos en los que participas y los que abres: sus mensajes nuevos llegan al momento, y los de un hilo que no estás viendo se cuentan como nuevos en la lista de hilos (el hilo aparece en negrita). También se cuentan los mensajes nuevos de los hilos que no sigues. **Stop following** deja de recibir los mensajes del hilo mostrado hasta que vuelvas a abrirlo. La cabecera de un hilo muestra quién está en él ahora.

**Mensajes.** Se escriben en Markdown (negrita, listas, código, enlaces...): **Enter** envía el mensaje y **Mayús+Enter** empieza una línea nueva. Por tu seguridad, el HTML que contenga un mensaje se muestra como texto. Los enlaces se abren en tu navegador.

**Buscar un hilo.** **Filter**, encima de la lista, funciona como el de las sesiones del asistente de IA: los hilos con todas las palabras en su título, o con su número (`#123`), y, con **Also in the messages**, en sus mensajes y en los nombres de quienes los escribieron, sigas el hilo o no. El hilo mostrado sigue abierto aunque el filtro lo oculte, y el filtro se borra al crear un hilo y al cerrar el chat room. Si el servidor Web tiene una versión anterior de KNote, la aplicación de escritorio filtra solo por el título y te lo indica.

**Imágenes.** Pega una imagen en la caja del mensaje o suéltala (png, jpg, gif o webp, hasta 5 MB) y se envía al hilo mostrado. Cada imagen se guarda como un recurso de la nota del hilo, en la carpeta de recursos del servidor Web (la misma que las imágenes de las notas, así que el servidor necesita su configuración de recursos: `ResourcesContainer` y su carpeta y URL), y se envía como un mensaje. Pulsa una imagen para verla a su tamaño.

**El hilo General.** Un script de KntScript que envía un mensaje (`SendChatMessage`, o `SendMessage` del controlador del chat) sin un hilo mostrado escribe en el hilo **General**, que se crea si no existe.

**Privacidad.** Los hilos son notas normales: cualquiera que pueda ver la carpeta **KNote Chat Room** del repositorio del servidor puede abrirlos, y sus imágenes se sirven como ficheros del servidor, como las imágenes de las notas. Los hilos del chat room quedan fuera cuando el asistente de IA busca en tus notas.

### Chat room (aplicación de escritorio)

**Identificarse en el servidor del chat room.** La aplicación de escritorio trabaja con sus propios repositorios, así que se identifica una vez en el servidor Web del chat room: en **Options**, pestaña **Chat room**, escribe la **chat hub url** (la dirección del servidor Web terminada en `/chathub`, p. ej. `https://servidor/KNote/chathub`), tu **usuario** y tu **contraseña** en ese servidor, y pulsa **Sign in**. KNote los comprueba y se conecta para probarlos; después guarda solo el token de acceso que da el servidor (cifrado, como los demás secretos de `KNoteData.config`) y olvida la contraseña. **Acepta** las opciones para conservarlo. El token dura un año: si el servidor lo rechaza (caducó, cambió tu contraseña o tu rol allí...), vuelve a identificarte. **Sign out** lo olvida, igual que cambiar la URL.

**Un servidor con varios repositorios.** Cada repositorio del servidor Web tiene su propio chat room. Si tu usuario y tu contraseña valen en más de uno, **Sign in** te identifica en todos a la vez (se guarda un token para cada uno, y sigue sin guardarse la contraseña), y el estado, debajo, los enumera. El chat room se elige en su ventana: la lista **Chat room of the repository**, encima de los hilos, conecta con el chat room de otro repositorio sin volver a pedir la contraseña; KNote recuerda tu elección. Solo el chat room conectado te avisa de sus mensajes nuevos. Son repositorios del servidor Web, no los enlazados en la aplicación de escritorio. Al actualizar el servidor a la versión con varios repositorios, vuelve a identificarte aquí una vez: los tokens anteriores se rechazan.

**La ventana.** **Chat room ...** en el menú la abre. Al arrancar, la aplicación se conecta en segundo plano con la ventana oculta, y muestra la ventana cuando otro usuario escribe en un hilo que sigues; cerrar la ventana solo la oculta. A la izquierda, la conversación del hilo mostrado y, debajo, la caja del mensaje; a la derecha, la lista **Threads** (**New**: los mensajes que han llegado desde la última vez que lo viste; **Activity**: su último mensaje). **New thread** pide su tema; **Stop following**, encima de la conversación, muestra también quién está ahora en el hilo; **Image ...** elige una imagen para enviarla. La barra de estado muestra la conexión, tu usuario y el servidor. El menú **Actions** los repite: **Send** (`Ctrl+Enter`), **Send image ...**, **New thread ...**, **Stop following the thread** y **Reconnect**. KNote recuerda la posición y el tamaño de la ventana, el ancho del panel de hilos y la altura de la caja del mensaje.

**Imágenes.** `Ctrl+V` en la caja del mensaje envía la imagen del portapapeles (una captura de pantalla, por ejemplo) o los ficheros de imagen copiados en el explorador de archivos; los ficheros de imagen también se pueden soltar sobre la caja del mensaje, o elegir con **Image ...**.

Si la conexión falla al arrancar, KNote te lo indica sin interrumpir y deja de conectarse al arrancar hasta que vuelvas a identificarte desde **Options**.

### Chat room (aplicación Web)

**Chat room**, en el menú lateral (rol Staff o superior), abre la página del chat room: la conversación del hilo mostrado a la izquierda, con sus participantes y quién está conectado ahora, y la lista **Threads** a la derecha, con los mensajes nuevos de cada uno. Arrastra la barra entre ambos para cambiar su tamaño (el navegador lo recuerda). La cabecera muestra el estado de la conexión, **Stop following**, **New thread** y el botón que abre el chat room en una ventana nueva.

La aplicación Web se conecta al chat room al iniciar sesión y lo deja al cerrarla, así que mientras está abierta te avisa de los mensajes nuevos de los hilos que sigues, aunque estés en otra página. Las imágenes se pegan en la caja del mensaje o se sueltan sobre la conversación; al pulsar una se abre en una pestaña nueva.

**En su propia ventana.** El botón que lo abre en una ventana nueva traslada el chat room, con el hilo mostrado, a una ventana propia, sin los menús de la aplicación, para tenerlo junto a tu trabajo; la ventana principal vuelve a Home. Solo hay una ventana del chat room: volver a abrirla la trae al frente. La ventana principal sigue los mismos hilos, así que te sigue avisando de sus mensajes nuevos. Si el navegador bloquea la ventana, permite las ventanas emergentes para el sitio de la aplicación.

### Home (aplicación Web)

Home es la primera página de la aplicación Web, y se puede ver sin iniciar sesión. Su cabecera muestra el nombre del repositorio, el mismo que en la aplicación de escritorio; en las demás páginas la barra superior lo muestra después de *KNote* (en un móvil solo cabe *KNote*). Sin iniciar sesión es el repositorio predeterminado del servidor; con la sesión iniciada, el repositorio que elegiste (ver *Iniciar sesión y repositorios (aplicación Web)*).

Home muestra las notas de la carpeta **Home** del repositorio, por prioridad y tema, 25 como mucho. Una descripción larga se muestra hasta sus 15 primeras líneas, difuminada al final: **Show more** la muestra entera y **Show less** la vuelve a acortar (y te lleva de vuelta a su nota si habías pasado de ella). Cuando Home tiene carpetas dentro, un panel a la derecha de las notas las muestra después de **Home**: elige una para ver sus notas, con el mismo orden. Home recuerda tu elección mientras la aplicación está abierta. En un móvil el panel es una fila encima de las notas.

Ahí solo aparecen las carpetas que están directamente dentro de Home, y cualquiera puede abrirlas, con sus notas, sin iniciar sesión, como la propia Home: deja ahí solo lo que pueda ser público.

El servidor Web da nombre a una base de datos nueva con el ajuste `Name` de su repositorio (ver *Repositorios del servidor Web (configuración del servidor)*); el ajuste antiguo `Alias` se sigue leyendo.

### Listas de notas (aplicación Web)

Las páginas **Tree panel**, **Notes filter** y **Quick search** muestran sus notas en la misma lista, con las columnas de la lista de notas de la aplicación de escritorio. Ocupa la ventana y va cargando más notas a medida que te desplazas; encima se muestra el total. El menú **View options** de la cabecera de la página agrupa las formas de ver las notas: **View note**, **Show preview** / **Hide preview** y **Extended list** / **Compact list**. **Extended list** / **Compact list** cambia entre todas las columnas y la vista compacta (número, tema, prioridad y etiquetas), que es la predeterminada; la elección vale para las tres páginas y el navegador la recuerda. La columna del tema mantiene un ancho mínimo: en una ventana estrecha la lista se desplaza en horizontal. En el panel del árbol, el árbol de carpetas tiene su propio desplazamiento.

**Seleccionar y abrir.** Un clic (también el derecho) selecciona una nota, que queda resaltada; un doble clic o **Enter** la edita (los usuarios que no pueden editar la ven). Las flechas, **RePág**, **AvPág**, **Inicio** y **Fin** mueven la selección. Al volver a la página (p. ej. desde el menú lateral), la lista está donde la dejaste, con la misma nota seleccionada.

**Acciones.** Los botones **Edit note** y **Delete note** de la cabecera de la página, y **View note** de su menú **View options**, actúan sobre la nota seleccionada. Un clic derecho sobre una nota, la tecla de menú contextual o **Mayús+F10** muestran sus acciones (**View**, **Edit**, **Delete**), y **Supr** borra la nota seleccionada tras confirmarlo. Las notas de **Home** muestran sus acciones en un menú **⋮**. Como en la aplicación de escritorio, todas las acciones están siempre disponibles: elegir una que tu rol no permite solo te indica qué rol hace falta. Crear, editar y borrar notas requieren el rol Staff o uno superior.

**Carpetas.** En el **Tree panel**, el menú **Folder** de la cabecera de la página crea una carpeta dentro de la seleccionada (**New folder**), edita o borra la carpeta seleccionada y vuelve a leer el árbol de carpetas (**Refresh tree**); un clic derecho sobre una carpeta del árbol muestra **Edit folder** y **Delete folder**. Gestionar carpetas requiere el rol ProjectManager o uno superior.

**Vista previa.** **Show preview** / **Hide preview**, en el menú **View options**, muestra, a la derecha de la lista, la nota seleccionada; cambia al seleccionar otra, y muestra los cambios de la nota cuando se guarda en su ventana. El panel se puede redimensionar con la barra que lo separa de la lista. La elección vale para las tres páginas y el navegador la recuerda, igual que los tamaños que des a los paneles de cada página.

**Ventanas de nota.** Ver, editar o crear una nota (**New note**) la abre en una ventana propia, sin los menús de la aplicación, para tenerla junto a la lista; las ventanas nuevas se abren en cascada desde la principal. Cada nota tiene una ventana de vista y otra de edición: volver a abrirla trae esa ventana al frente. Cada **New note** abre una ventana nueva, en la carpeta seleccionada en el panel del árbol; una vez guardada, es la ventana de edición de esa nota. Cuando una nota se guarda en su ventana de edición, las listas, Home y la ventana de vista de la nota la muestran cambiada. El botón de salida de la ventana de edición la cierra, preguntando antes si hay cambios sin guardar (igual que al cerrar la ventana). Si el navegador bloquea la ventana, permite las ventanas emergentes para el sitio de la aplicación. El chat room y el asistente de IA también se pueden abrir en una ventana propia (ver sus apartados).

**Admin panel.** Las listas de usuarios, tipos de nota, tipos de traza y atributos funcionan igual: un clic selecciona una fila, los botones **Edit** y **Delete** de la cabecera actúan sobre ella, un clic derecho muestra las mismas acciones y un doble clic edita el elemento. Los tipos del sistema, y sus atributos, se muestran aparte, con la casilla de debajo de la lista, y solo se leen (ver *Tipos del sistema* en *Repositorios*). Esas listas se ordenan pulsando sus cabeceras y tienen su propio desplazamiento. En **Folders management**, los botones de la cabecera editan o borran la carpeta seleccionada; un clic derecho sobre una carpeta muestra las mismas acciones y un doble clic la edita.

**Ordenar.** Al pulsar la cabecera de una columna la lista se ordena por ella; un segundo clic invierte el orden y un tercero vuelve al orden propio de la lista. En el panel del árbol cada carpeta se abre con su orden de notas, como en la aplicación de escritorio: por número de nota, un orden fijo o, si la carpeta sigue el último orden usado, el último elegido en cualquiera de las dos aplicaciones (ordenar las notas de la carpeta lo guarda). El orden de notas de una carpeta se define en su formulario de edición (**Folders**), con las mismas opciones que en la aplicación de escritorio.

**Volver a la lista.** Después de abrir una nota, la lista se muestra como estaba: la misma carpeta, filtro o búsqueda, el mismo orden y la misma posición, con una marca a la izquierda de la nota que abriste.

### Impresión y exportación (aplicación Web)

El menú **Print/Export** de las páginas **Tree panel**, **Notes filter** y **Quick search** tiene los mismos informes que la aplicación de escritorio. Trabajan sobre la lista entera de la página (todas sus notas, no solo las cargadas en pantalla), en el orden y con las columnas que muestra (vista compacta o extendida). Requieren el rol Staff o uno superior.

| Opción | Resultado |
|---|---|
| **Print list ...** | La lista como una tabla, en horizontal, encabezada por la ruta de la carpeta o por un resumen de la búsqueda o el filtro. |
| **Print as book ...** | Un libro: portada, índice y un capítulo por cada nota, en el orden de la lista. El título del capítulo es el topic de la nota y su texto, la descripción de la nota. El índice enlaza con los capítulos pero no lleva números de página: el navegador no los puede conocer antes de imprimir. Un libro de más de 100 notas puede tardar mucho en generarse, así que KNote pregunta antes. |
| **Print note details ...** | Toda la información de la nota seleccionada, tal como está guardada: propiedades, descripción, atributos, recursos (con una miniatura de las imágenes), tareas y notas trazadas. Disponible cuando hay una nota seleccionada. |
| **Export to CSV ...** | El mismo contenido que la lista impresa, como fichero CSV que descarga el navegador. |

**Previsualización, impresora y PDF.** Cada impresión abre una previsualización en la aplicación, que muestra el informe en cuanto se genera; cerrarla antes lo cancela (útil con un libro grande). **Print ...** abre el diálogo de impresión del navegador solo para el informe: elige la impresora o *Guardar como PDF*. La cabecera de página y la numeración las dibujan Edge y Chrome; otros navegadores pueden omitirlas. Los enlaces de un informe se abren en otra pestaña.

**Idioma y ficheros CSV.** Las fechas y los números se escriben como los escribe el idioma de tu navegador, y el fichero CSV usa su separador de listas (`;` en español, por ejemplo) y la codificación UTF-8, de modo que Excel lo abre directamente. Como en la aplicación de escritorio, el nombre de fichero propuesto describe la carpeta, búsqueda o filtro de la lista, y un texto que empieza por `=`, `+`, `-` o `@` se escribe con un apóstrofo delante.

### Editor de notas (aplicación Web)

Una nota se edita en su propia ventana. Su cabecera muestra el número de la nota (*New* hasta que se guarda) bajo su icono, y su tema y, debajo, la ruta completa de su carpeta, su tipo y sus etiquetas, con **Save and new**, **Save** y el botón que cierra la ventana (pregunta antes si hay cambios sin guardar).

Una nota abierta para leer (**View**, o una cita como #123) también tiene su propia ventana: su botón del lápiz, a la izquierda del de cerrar, abre el editor de la nota (rol Staff o superior; si no, un aviso dice qué rol hace falta). Debajo de la descripción, el visor (y la vista previa junto a las listas de notas) muestra el número de la nota, sus etiquetas y sus fechas de creación y modificación en una línea, o en dos si no cabe.

- **Overview**: el tema y la descripción y, a la derecha, los detalles de la nota (carpeta, tipo, prioridad, etiquetas) y su registro (número, fechas, estado). La descripción se escribe en Markdown, con una barra para sus formatos (títulos, negrita, listas, tareas, enlaces, imágenes, tablas...): cada herramienta actúa sobre el texto o las líneas seleccionados, y pulsarla otra vez quita el formato. `Ctrl+B`, `Ctrl+I` y `Ctrl+K` ponen negrita, cursiva y un enlace; **Link** e **Image** escriben el enlace con su dirección seleccionada, lista para escribirla (si lo seleccionado es una dirección, se selecciona su texto). `Ctrl+Z` y **Undo** deshacen también las herramientas. Se escribe igual de rápido en una nota larga que en una corta. **Preview** la muestra tal como se ve. El navegador recuerda cuál de los dos usas.
- **Contenido bloqueado**: el interruptor **Content** del registro bloquea la descripción de la nota: se muestra, pero no se edita, hasta que se desbloquea. El bloqueo se guarda con la nota y es el mismo que pone la aplicación de escritorio.
- **Attributes**: los campos del tipo de la nota y los generales; los obligatorios llevan un asterisco.
- **Resources**: los ficheros de la nota como tarjetas. Al pulsar un recurso se ve en la ventana de la nota, sin salir de ella: imágenes (pulsa la imagen para verla a su tamaño), PDF, vídeo, audio y ficheros de texto; los demás ficheros se abren en otra pestaña de la ventana principal. Cualquier fichero se puede editar (su descripción y su orden, no el fichero), abrir en otra pestaña, insertar en la descripción (donde estaba su cursor, en un párrafo propio; al final si no se ha usado) o borrar. **Add resource** sube un fichero: suéltalo en la zona, pégalo o pulsa para elegirlo.
- **Tasks**: como en la aplicación de escritorio, la lista de tareas (por prioridad) y, a su lado, la tarea seleccionada: para quién es, su prioridad, fechas y tiempos, y su descripción tal como se ve (puede ser larga, con imágenes). Arrastra la barra que las separa para cambiar su tamaño (el navegador lo recuerda); en una ventana estrecha la tarea va debajo de la lista. Una tarea resuelta se marca como tal y su texto se lee como el de las demás. **Add task**, **Edit** o un doble clic abren la tarea: su tema, su usuario, su descripción (Markdown, con **Preview**), su planificación y su progreso. Una tarea nueva es tuya, va tras las demás y empieza ahora; al resolver una tarea sin fecha de fin se le pone la actual.

- **Alarms**: las alarmas de la nota, las mismas que en la aplicación de escritorio, por fecha: cuándo vence cada una, cada cuánto se repite, cómo se avisa, para qué usuario, si está activada y su comentario. **Add alarm** abre una nueva para ti, para ahora, avisada como *Application info*; **Edit**, un doble clic o **Enter** abren una alarma, y el botón de borrar la elimina (pregunta antes). En la alarma: su **Date and time**, **Repeat** (una vez, cada día, semana, mes o año, o cada pocos minutos, que pide los minutos), **Activated** (una alarma desactivada se guarda pero nunca avisa), **Notification**, **User** y **Comment**. Están los cuatro avisos de la aplicación de escritorio: la aplicación Web avisa de las alarmas *Application info* (ver *Alarmas (aplicación Web)*), las *Email* las envía el servidor cuando las tiene activadas (ver *Alarmas de correo enviadas por el servidor (configuración del servidor)*) o la aplicación de escritorio, y las *Post-it* y *Run KntScript* solo las procesa la aplicación de escritorio. Una alarma se guarda al momento, sin guardar la nota; el diálogo sigue abierto si el servidor la rechaza.

- **Trace notes**: como en la aplicación de escritorio, las relaciones de la nota con otras notas, en dos listas: **Trace notes from** (otras notas que llevan a esta) y **Trace notes to** (otras notas a las que lleva esta). Cada relación muestra la otra nota (número, tema y etiquetas), su tipo, su orden y su peso. **Add** abre la relación: la otra nota, que se elige con **Select** (una búsqueda de texto o recorriendo el árbol de carpetas; la propia nota no se puede elegir), su **Type** (opcional; los tipos se mantienen en el panel de administración), **Order** y **Weight**; el diálogo muestra el sentido de la relación. Las mismas dos notas solo se pueden trazar una vez en el mismo sentido con el mismo tipo (también sin tipo). Una relación se guarda al momento, sin guardar la nota. En cada fila están **Edit**, el botón que la quita (pide confirmación; la otra nota no se borra) y el que abre la otra nota en su ventana; un doble clic también la abre. Debajo, las notas que KNote sugiere relacionar con ella, con **Confirm ...** y **Dismiss** (ver *Sugeridas por KNote* en *Búsqueda por significado*). **Graph ...** dibuja la nota y sus relaciones (ver *Grafo de una nota*).

Una nota nueva tiene que guardarse antes de añadirle recursos, tareas, alarmas o notas trazadas, y borrar un recurso, una tarea o una alarma pide confirmación. Los diálogos del panel de administración (usuarios, carpetas, tipos de nota, tipos de traza, atributos) y los de acceso y registro siguen el mismo estilo: etiquetas encima de los campos, agrupados en secciones.

### Alarmas (aplicación Web)

Mientras tienes la sesión iniciada como Staff o superior, la aplicación Web consulta tus alarmas *Application info* cada minuto (el servidor decide cada cuánto) y te avisa cuando vence una: con un aviso arriba a la derecha mientras la aplicación está en pantalla (un clic abre la nota), o como notificación de tu sistema si no lo está, si lo permitiste. Cada alarma se avisa una vez, en un solo sitio: si la recibe antes la aplicación de escritorio u otra pestaña de la aplicación Web, no se vuelve a avisar (otra pestaña de la aplicación Web también la muestra en su panel).

Los avisos se quedan en el panel **Alarms**, que se abre con la campana de la cabecera (indica cuántos hay), hasta que los quitas: cada uno con el número y el tema de la nota, el comentario de la alarma, cuándo venció y cuándo se te avisó. Un clic en el tema abre la nota en su ventana de edición; el botón **×** quita un aviso, y **Remove all** los quita todos (pregunta antes). **Allow** pide al navegador que deje a la aplicación Web mostrar notificaciones del sistema (una vez; si las bloqueaste, el panel lo dice y puedes volver a permitirlas en la configuración del navegador para el sitio).

Los avisos se guardan en este navegador, una lista por repositorio y usuario, como la aplicación de escritorio guarda las filas de su panel de alarmas en tu carpeta de usuario: los comparten las pestañas de la aplicación, pero no otro navegador u otro equipo. El aviso de una alarma que se borró, o que se cambió a otro usuario o a otro tipo de aviso, desaparece la próxima vez que se abre la aplicación. Solo consulta las alarmas la ventana principal, no las ventanas de las notas, del asistente de IA o del chat room.

### Calendario de alarmas (aplicación Web)

**Alarms calendar**, en el menú lateral, muestra las alarmas de las notas en un calendario, para verlas, no para cambiarlas (puede abrirlo cualquier usuario). La barra de herramientas elige la vista (**Day**, **Week** o **Month**: día, semana o mes) y la mueve: las flechas van al día, semana o mes anterior o siguiente, y **Today** vuelve a hoy. Debajo, los filtros: **User** (empieza contigo; *All users* muestra las de todos, también las que no tienen usuario), **Periodicity** (periodicidad), **Notification** (cómo se avisa; de cada uno se pueden elegir varios, y ninguno es todos) e **Include deactivated** (incluir las desactivadas). La línea bajo el título de la página dice cuántas alarmas y activaciones tiene el periodo mostrado. **Refresh** (actualizar) vuelve a leer el periodo mostrado, con la misma vista y los mismos filtros; el calendario lo hace solo cuando se guarda o se borra una alarma, o se guarda una nota, en otra ventana de la app en este navegador (lo que se cambia en otro navegador, o lo cambia otro usuario, se ve con **Refresh**).

Cada alarma se marca en el día y la hora en que salta, con el icono de su aviso y el número y el tema de su nota. Una alarma periódica se marca cada vez que salta: su fecha es la próxima activación, y se repite cada día, semana, mes o año (o cada pocos minutos) desde que se creó su nota; una alarma *Once* (una vez), solo en su fecha. La próxima activación de una alarma va en negrita con el color principal, las que ya saltaron se ven atenuadas y una alarma desactivada (solo con *Include deactivated*, en su fecha) solo con el borde; al pasar el ratón sobre una alarma se dice con palabras. En las vistas de semana y mes una alarma de cada pocos minutos se muestra una vez al día, con cuántas veces salta ese día; la vista de día las muestra todas. Pulsar el número de un día en la vista de mes abre ese día.

Pulsa una alarma para verla a la derecha: cuándo salta, su próxima activación, su periodicidad, cómo se avisa, su usuario y su comentario y, debajo, el tema y la descripción de su nota, con los botones que abren la nota (desde Staff se puede editar, con sus alarmas). La alarma seleccionada sigue a la derecha con sus datos nuevos cuando el calendario se vuelve a leer, y avisa cuando ya no salta en el periodo mostrado; si se borró, la parte derecha se vacía. Arrastra la barra entre el calendario y la alarma para cambiar su tamaño (el navegador lo recuerda, y la vista elegida). En una ventana estrecha la alarma va debajo del calendario.

### Panel de tareas (aplicación Web)

**Tasks panel**, en el menú lateral, muestra las tareas de las notas desde el punto de vista de las tareas: las de un periodo de tiempo, en tres columnas, **Resolved** (resueltas), **In progress** (en curso) y **Pending** (pendientes), con cuántas tiene cada una. Puede abrirlo cualquier usuario; muestra las tareas, no las cambia.

**El periodo.** **Days**, **Weeks** o **Months** (días, semanas o meses) y **Size** (cuántos; 3 al principio) eligen su duración; abarca días completos, semanas de lunes a domingo o meses completos, centrado en hoy (con un tamaño par, la unidad que sobra va al pasado). Las flechas dobles lo mueven tanto como dura, las simples un día, semana o mes, **Today** lo devuelve a hoy y **Go to** salta a una fecha. Cambiar la unidad o el tamaño conserva la fecha en la que está centrado. El periodo mostrado se escribe entre las flechas, con *Not including today* cuando no incluye hoy, y la línea bajo el título de la página dice cuántas tareas de los filtros quedan fuera de él. El navegador recuerda la unidad y el tamaño.

**Qué tareas y en qué columna.** Una tarea está en el periodo si sus días, desde su inicio hasta su fin (o hasta hoy, mientras está abierta), lo tocan. Va en su columna tal como estaba el último día del periodo o hoy, lo que llegue antes: **Pending** si aún no había empezado, **Resolved** si ya había terminado y **In progress** si no. Así un periodo pasado muestra el estado de entonces (una tarea resuelta más tarde está ahí *In progress*, y lo dice). Una tarea está resuelta cuando tiene fecha de fin; una marcada como resuelta sin ella, una con fecha de fin sin marcar como resuelta, una sin fecha de inicio (se usa su fecha de creación) o una que termina antes de empezar se muestran igualmente, marcadas *Inconsistent data* (datos inconsistentes). Nunca se muestran las tareas de las sesiones del asistente de IA ni de los hilos del chat room. Las pendientes y en curso se ordenan por inicio (las más antiguas primero) y las resueltas por fin (las últimas primero); cada columna muestra 40 y **Load more** las siguientes.

**Las tarjetas** muestran la nota (número, tipo y tema), el tema de la tarea, sus fechas, su usuario y sus indicadores: cuánto lleva abierta, cuánto duró o cuándo empieza y, solo si tiene fecha de fin prevista, cuánto va con retraso o su desviación (una tarea sin fechas previstas nunca está retrasada).

**Los filtros**: **Note type** (tipo de la nota), **User** (empieza contigo; *All users* muestra las de todos), **Note tags** (etiquetas de la nota: palabras separadas con espacios o comas, las tareas de notas con cualquiera de ellas), **Search** (en el tema y la descripción de la tarea y en el tema de la nota; un número, o `#` y un número, es el número de una nota) y la carpeta de la nota (con sus subcarpetas). **Clear filters** los quita. Un periodo sin tareas lo dice, con **Go to today** (ir a hoy) y **Go to the nearest task** (ir a la tarea más cercana); cuando ninguna tarea cumple los filtros, **Show every user's tasks** quita el filtro de usuario.

Pulsa una tarea para verla a la derecha: su columna, tema y nota, por qué sus datos son inconsistentes (si lo son), sus fechas reales y previstas, cuánto lleva abierta o cuánto duró, su retraso o desviación, su prioridad y tiempos, una barra con sus días frente al periodo mostrado (y hoy), su descripción y, debajo, el tema y la descripción de su nota, con los botones que abren la nota (desde Staff se puede editar, con sus tareas). La tarea seleccionada sigue a la derecha, con sus datos nuevos, al cambiar el periodo o al volver a leer el panel, y avisa cuando ya no está en él; si se borró, la parte derecha se vacía. **Refresh** (actualizar), junto a **Go to**, vuelve a leer el panel tal como está: el mismo periodo y los mismos filtros, la tarea seleccionada y tantas tareas en cada columna como muestra (también las de **Load more**). El panel lo hace solo cuando se guarda o se borra una tarea, o se guarda una nota, en otra ventana de la app en este navegador (lo que se cambia en otro navegador, o lo cambia otro usuario, se ve con **Refresh**). En una ventana estrecha se muestra una columna cada vez (la eligen los botones de encima) y la tarea va debajo.

### Apariencia (aplicación Web)

El botón de la paleta de la barra superior de la aplicación Web abre el panel **Appearance**, donde eliges el **tema** (Software, Standard, Material, Humanistic o Default), el **modo** (claro u oscuro), el estilo de la **cabecera de Home** (*Soft*, un tinte suave del color del tema, o *Ink*, oscura) y el **alto contraste (WCAG)**, que hace más fáciles de distinguir los textos y los bordes. Los cambios se aplican al momento. Ahí eliges también el **idioma** (ver *Idioma de la interfaz*). El botón del sol / la luna, a su lado, cambia directamente entre claro y oscuro. Tu navegador recuerda la elección (en cookies), así que cada navegador conserva la suya.

El botón de las tres rayas, a la izquierda de la barra superior, cambia el menú lateral entre sus iconos con sus nombres y solo los iconos, una barra estrecha que deja más sitio a la página; con solo los iconos, cada uno muestra su nombre al pasar el ratón por encima. El navegador recuerda la elección; mientras no la hagas, en un móvil se ven solo los iconos.

### Iniciar sesión y repositorios (aplicación Web)

Un servidor Web puede servir varios repositorios. Trabajas en uno cada vez, elegido al iniciar sesión, y ves los repositorios donde existe tu usuario con la misma contraseña.

- **Iniciar sesión.** Escribe tu usuario y tu contraseña. Si valen en un solo repositorio, entras en él. Si valen en varios, KNote te pregunta en cuál (**Choose a repository**). Nadie ve la lista de repositorios sin iniciar sesión.
- **Cambiar de repositorio.** **Change repository**, en tu menú de usuario, vuelve a pedir tu contraseña y te deja elegir otro repositorio; la aplicación vuelve a Home en él. El pie y la barra superior muestran el repositorio en el que estás.
- **Ventanas de notas.** Una ventana abierta de una nota, del asistente de IA o del chat room se queda en el repositorio en el que se abrió, aunque cambies de repositorio en la ventana principal: un aviso arriba lo dice, para que guardes lo que estés haciendo y la cierres. Tus otras pestañas de la aplicación siguen el cambio.
- **Registrarse.** Un usuario nuevo se registra en el repositorio predeterminado del servidor. Un Admin da de alta usuarios en el repositorio de su sesión (**Admin panel → Users**).

### Tu cuenta (aplicación Web)

Una vez dentro, tu nombre de usuario en la barra superior abre tu menú (en un móvil solo se ve su icono):

- **My profile**: tu nombre completo y tu correo, en el repositorio en el que estás. Solo un Admin puede cambiar tu nombre de usuario. Cambiar el correo pide tu contraseña actual.
- **Change password**: tu contraseña actual y la nueva, dos veces (al menos 8 caracteres, distinta de tu nombre de usuario). Como en la aplicación de escritorio, cambia en el repositorio en el que estás y en los demás repositorios del servidor donde tu contraseña actual te deja entrar; KNote te dice dónde ha cambiado. Se cierran tus sesiones en otros navegadores y dispositivos; la que estás usando sigue.
- **Change repository**: ver *Iniciar sesión y repositorios (aplicación Web)*.
- **Sign out**.

**¿Olvidaste tu contraseña?** El diálogo de acceso tiene el enlace **Forgot your password?**: escribe tu nombre de usuario o tu correo y pulsa **Send link**. Si existe ese usuario con un correo, el servidor le envía un enlace para poner una contraseña nueva. La contraseña nueva se pone en todos los repositorios del servidor donde tienes ese mismo usuario y correo (el mensaje dice cuáles), así que las mismas credenciales vuelven a abrirlos todos; una cuenta con el mismo nombre de usuario y otro correo recibe su propio enlace en su dirección. La respuesta es la misma en los dos casos, así que nadie puede averiguar quién está registrado. El enlace sirve una vez, durante 30 minutos por defecto, y abre la página **Set a new password**, que pone la contraseña, cierra tus otras sesiones y te deja dentro (eligiendo el repositorio, si hay varios). El servidor tiene que estar configurado (ver *Restablecer la contraseña por correo (configuración del servidor)*); si no, el diálogo dice que no está disponible. Un Admin también puede poner la contraseña de un usuario: **Admin panel → Users**, editar el usuario, **Set password** (se cierran también las sesiones de ese usuario).

**Sesiones.** Una sesión dura un año, salvo que cambie tu contraseña. Cuando el servidor rechaza la tuya, la aplicación Web cierra la sesión y te avisa; si cambiaste la contraseña en otra ventana de la aplicación, esta sigue con la sesión nueva. Al actualizar el servidor a la versión con varios repositorios, todos vuelven a entrar una vez: las sesiones de versiones anteriores se rechazan (en la aplicación de escritorio, vuelve a identificarte en el chat room desde **Options**).

**Demasiados intentos.** El servidor limita, por dirección, los intentos de acceso (10 por minuto) y las peticiones para restablecer la contraseña (10 por hora); pasado ese límite, pide que lo intentes más tarde.

### Asistente de IA (aplicación Web)

**AI Assistant**, en el menú lateral (rol Staff o superior), abre la versión Web del asistente. Su cabecera muestra la lista de modelos de IA (configurados en el servidor, ver más abajo), el botón **New conversation** y el que abre el asistente en una ventana nueva; el panel **Sessions** de la derecha muestra tus sesiones, como en la aplicación de escritorio (ver *Sesiones del asistente de IA*), y la sesión en la que estás muestra los tokens de su conversación. Arrastra la barra entre la conversación y la caja de la pregunta para hacer la caja más alta o más baja.

Escribe una pregunta en el cuadro de abajo y pulsa el botón de enviar (o `Ctrl+Enter`). La respuesta aparece a medida que se escribe; mientras llega puedes detenerla con el botón de parar, y entonces la pregunta vuelve al cuadro. Una respuesta que falla o que detienes no forma parte de la conversación y no se guarda.

El asistente puede buscar en tus notas y crear tareas, como en la aplicación de escritorio. Una nota que crea se guarda en la carpeta raíz (Home) del repositorio: KNote te lo indica, y el chat muestra un enlace que la abre en su ventana de edición.

Cambiar el modelo de IA de una conversación ya empezada inicia una conversación nueva (KNote lo pregunta antes). Por tu seguridad, el HTML que contenga una respuesta se muestra como texto, nunca como parte de la página.

**En su propia ventana.** El botón que lo abre en una ventana nueva traslada el asistente, con la sesión en la que estás, a una ventana propia, sin los menús de la aplicación; la ventana principal vuelve a Home. No se puede usar mientras llega una respuesta. Solo hay una ventana del asistente: volver a abrirla la trae al frente. Cerrar esa ventana mientras llega una respuesta, o cuando la conversación no se pudo guardar, pregunta antes.

### KNote Local (la aplicación Web en tu equipo)

KNote Local es la aplicación Web funcionando entera dentro de tu equipo, sin internet, en Windows, macOS y Linux: el mismo servidor y la misma aplicación, escuchando solo en `http://127.0.0.1`, arrancados por el lanzador de KNote. Su guía, desde instalarlo hasta su configuración, es [KNoteLocal_es.md](KNoteLocal_es.md).

En KNote Local el **panel de administración** tiene una pestaña más, **This computer** ("Este equipo"), para un Admin y solo desde el propio equipo:

- **Repositories**: **New repository** (una base de datos SQLite vacía en la carpeta de datos), **Link existing database** (una base de datos SQLite del equipo, por ejemplo la de la aplicación de escritorio: las dos aplicaciones pueden usarla a la vez), **Link SQL Server**, y en cada fila **Rename**, **Make default** (el repositorio de los registros y de los visitantes) y **Unlink** (solo se quita de la lista: la base de datos nunca se borra). Los cambios se aplican al momento.
- **AI providers** del asistente (**Kind** **Chat**; el primero es el predeterminado) y de la búsqueda por significado (**Kind** **Embeddings**), con sus claves de acceso guardadas cifradas y que nunca se vuelven a mostrar (vacía conserva la guardada; la clave de búsqueda web de un proveedor de Ollama también se puede quitar), y **Test** para comprobar cada uno.
- **E-mail**: la cuenta SMTP desde la que salen las alarmas *Email*. Las alarmas se activan en cada repositorio, en **Background jobs → Scheduled → Settings ...** (apagadas de serie; si las activas, desmarca **Process Email alarms** en las opciones de la aplicación de escritorio).
- **Local server**: su dirección, carpeta de datos y versión, su **Port** (se aplica la próxima vez que arranque), **Background work on this computer** (encendido por defecto, ver *Trabajos en segundo plano*) y **Stop local server**.

Para entrar en una base de datos de la aplicación de escritorio necesitas una contraseña: si en la aplicación de escritorio entras con tu cuenta de Windows, ponte una allí antes (**My account → Change password**).

### Repositorios del servidor Web (configuración del servidor)

Un servidor Web con un repositorio lo configura en la sección `RepositoryRef`, como siempre. Para varios, usa en su lugar la lista `Repositories` (tiene prioridad cuando no está vacía), con los mismos campos e `IsDefault` para el repositorio predeterminado (el de Home sin iniciar sesión y el de los registros nuevos; sin él, el primero):

```json
"Repositories": [
  { "Name": "Work", "Orm": "EntityFramework", "Provider": "Microsoft.Data.SqlClient", "ConnectionString": "...",
    "ResourcesContainer": "NotesResources", "ResourcesContainerRootPath": "", "ResourcesContainerRootUrl": "", "IsDefault": true },
  { "Name": "Personal", "Orm": "Dapper", "Provider": "Microsoft.Data.Sqlite", "ConnectionString": "Data Source=D:\\KNote\\Personal.db",
    "ResourcesContainer": "NotesResources", "ResourcesContainerRootPath": "D:\\KNote\\PersonalResources", "ResourcesContainerRootUrl": "/PersonalResources" }
]
```

Guarda las cadenas de conexión en los secretos de usuario del servidor o en variables de entorno (`Repositories__0__ConnectionString`...). Cada repositorio necesita su propia carpeta y URL de recursos: solo uno puede dejarlas vacías (la carpeta y la dirección del propio servidor). Al arrancar, el servidor abre todos los repositorios; uno que no se puede abrir, una copia de otra base de datos (el mismo identificador, como en la aplicación de escritorio) o uno que compartiría los recursos de otro se deja fuera, y el log del servidor dice por qué.

### Proveedores de IA de la aplicación Web (configuración del servidor)

Los modelos de IA que ofrece la aplicación Web se configuran en el servidor, en la sección `ai` de `appsettings.json`, con los mismos campos que los proveedores de IA de la aplicación de escritorio:

```json
"ai": {
  "providers": [
    { "alias": "OpenAI gpt-4o-mini", "provider": "OpenAI", "model": "gpt-4o-mini", "apiKey": "" },
    { "alias": "Anthropic Claude Haiku 4.5", "provider": "Anthropic", "model": "claude-haiku-4-5", "apiKey": "" },
    { "alias": "Ollama llama3.1", "provider": "Ollama", "model": "llama3.1", "host": "http://localhost:11434" }
  ]
}
```

| Campo | Significado |
|---|---|
| `alias` | El nombre que se muestra en la lista. |
| `provider` | `OpenAI`, `Anthropic` u `Ollama`. |
| `model` | El modelo de ese proveedor. |
| `apiKey` | La clave de API (OpenAI y Anthropic). Déjala vacía en `appsettings.json`: ver más abajo. |
| `host` | La dirección del servidor de Ollama (solo Ollama). |
| `webSearchApiKey` | Opcional, solo modelos de chat de Ollama: la clave de API de una cuenta de ollama.com, para que el asistente pueda buscar en Internet. Un secreto, como `apiKey`. |
| `kind` | `Chat` (por defecto) para los modelos del asistente, o `Embeddings` para los modelos de la búsqueda por significado (solo Ollama y OpenAI; ver *Búsqueda por significado (KNote Atlas)*). |
| `contextWindow` | Opcional, solo modelos de chat de Ollama: el tamaño de contexto en tokens (vacío: el del modelo; ver *Modelos locales grandes con Ollama*). |

El primer proveedor válido es el predefinido (del tipo `Chat`: los de `Embeddings` no se ofrecen al asistente). Un proveedor cuya configuración no es válida se descarta (el log del servidor indica por qué). Un modelo de embeddings se añade igual:

```json
{ "alias": "Ollama qwen3-embedding", "provider": "Ollama", "kind": "Embeddings", "model": "qwen3-embedding:0.6b", "host": "http://localhost:11434" }
```

**Claves de API.** No las escribas nunca en `appsettings.json`. En desarrollo, guárdalas en los secretos de usuario (user secrets) del servidor, según la posición del proveedor en la lista (`ai:providers:0:apiKey`, `ai:providers:1:apiKey`...):

```powershell
dotnet user-secrets set "ai:providers:0:apiKey" "sk-..." --project Server/KNote.Server.csproj
```

Lo mismo con la clave de búsqueda web de Ollama (`ai:providers:2:webSearchApiKey`). En un servidor, usa variables de entorno (`ai__providers__0__apiKey`) o el almacén de secretos de tu hosting. Si una clave está vacía, el servidor usa la variable de entorno `OPENAI_API_KEY` o `ANTHROPIC_API_KEY`. Las claves nunca llegan al navegador: la aplicación Web solo recibe el alias, el proveedor y el modelo de cada una.

### Restablecer la contraseña por correo (configuración del servidor)

El *Forgot your password?* de la aplicación Web envía los enlaces con una cuenta SMTP del servidor. Se configura en tres secciones; como las claves de API, guarda la contraseña en los secretos de usuario del servidor o en variables de entorno (`Email__Password`), nunca en `appsettings.json`:

```json
"PasswordReset:PublicBaseUrl": "https://miservidor/KNote/",
"PasswordReset:LinkMinutes": "30",
"Email:Host": "smtp.gmail.com",
"Email:Port": "587",
"Email:EnableSsl": "true",
"Email:FromAddress": "micuenta@gmail.com",
"Email:FromDisplayName": "KNote",
"Email:Username": "micuenta@gmail.com",
"Email:Password": "...",
"RateLimits:SignInPerMinute": "10",
"RateLimits:PasswordResetPerHour": "10"
```

| Ajuste | Significado |
|---|---|
| `PasswordReset:PublicBaseUrl` | La dirección de la aplicación Web tal como la abren sus usuarios, terminada en `/KNote/`: los enlaces apuntan ahí. Nunca se toma de la petición, cuyo host se puede falsear. |
| `PasswordReset:LinkMinutes` | Cuánto dura un enlace (de 5 minutos a un día; 30 por defecto). |
| `Email:*` | La cuenta SMTP. Sin `Username`, se usa `FromAddress` para autenticarse. |
| `RateLimits:*` | Intentos por dirección del cliente. Detrás de un proxy inverso todos los clientes comparten su dirección. |

Sin `PublicBaseUrl`, `Email:Host` o `Email:FromAddress`, restablecer la contraseña por correo está desactivado. Un enlace que no se puede enviar queda en el log del servidor.

**Gmail.** Gmail no acepta la contraseña de la cuenta: activa la verificación en dos pasos en tu cuenta de Google, crea una *contraseña de aplicación* en <https://myaccount.google.com/apppasswords> y usa sus 16 letras, sin espacios, como `Email:Password`. `FromAddress` tiene que ser la dirección de la cuenta. Cambiar la contraseña de Google revoca las contraseñas de aplicación. La misma contraseña de aplicación sirve en la aplicación de escritorio (**Options → Email**).

### Alarmas de correo enviadas por el servidor

El servidor Web puede enviar las alarmas *Email* de todos los usuarios de un repositorio, sin que nadie tenga abierta la aplicación de escritorio ni la aplicación Web. Se activan en cada repositorio y vienen apagadas de serie, ya que la aplicación de escritorio también las envía: un Admin abre **Background jobs** (el icono de la parte superior) → **Scheduled** → **Settings ...**, activa **Email alarms** y elige cada cuánto busca el servidor las que han vencido (cada minuto de serie). Si varios servidores usan el mismo repositorio, solo uno de ellos envía sus alarmas: **Handled by** dice cuál.

Las versiones anteriores las activaban en la configuración del servidor, con `Alarms:Email:Enabled` y `Alarms:Email:IntervalSeconds`. Esos ajustes ya no se usan (el servidor escribe un aviso en su log si los encuentra): activa las alarmas en cada repositorio.

El único ajuste de las alarmas que sigue en la configuración del servidor es cada cuánto consulta la aplicación Web las alarmas *Application info* de su usuario:

```json
"Alarms:AppInfoCheckSeconds": "60"
```

| Ajuste | Significado |
|---|---|
| `Alarms:AppInfoCheckSeconds` | Cada cuánto consulta la aplicación Web las alarmas *Application info* de su usuario (de 15 segundos a una hora; 60 por defecto). |

Los correos salen por la cuenta SMTP del servidor (la sección `Email:*` de *Restablecer la contraseña por correo*; sin `Email:Host` o `Email:FromAddress` no se envía ninguno, y **Scheduled** lo dice) al correo del usuario de cada alarma, con el tema de la nota como asunto y el comentario de la alarma y la descripción de la nota como texto, como los envía la aplicación de escritorio. Si falla el servidor SMTP, la alarma se vuelve a enviar la siguiente vez; si el usuario no tiene correo, el fallo se escribe en el comentario de la alarma. Las horas de las alarmas son la hora local del servidor.

Cuando las envía el servidor, desmarca **Process Email alarms** en las opciones de la aplicación de escritorio (**Options → Email**) en todos los equipos: cada alarma se envía una sola vez de todos modos (la envía quien la recibe primero), pero así salen todas desde la cuenta del servidor.

(This program is under construction and the documentation isn't ready yet. Thanks for your patience!)