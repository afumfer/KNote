# CLAUDE.md

Guía de `Service`, la capa de negocio común a `Server` y `ClientWin`. Lee antes el `CLAUDE.md` raíz. El detalle de cada
funcionalidad está en `Docs/Dev/` (tabla en el `CLAUDE.md` raíz).

## Estructura

- `Core/`: `KntService`/`IKntService` (una propiedad por dominio: `Notes`, `Folders`, `Users`, `History`, `SemanticSearch`,
  `Jobs`…), `KntServiceBase.ExecuteCommand`, `ServiceRef` (el servicio de cada repositorio de `ClientWin`),
  `KntRepositoryFactory` y las piezas comunes (`KntHistory`, `KntSystemNotes`, `KntHtmlSanitizer`, `KntPasswordHasher`…).
- `Interfaces/` + `Services/`: un par interfaz/implementación por dominio; cada operación construye un comando.
- `ServicesCommands/`: los comandos (`KntXxxCommands.cs`, sobre `IPluginCommand`/`KntCommandServiceBase`). **Es la capa que
  ejecuta KntScript**: para cambiar lo que puede hacer un script, se cambia aquí, no en `Services/`.
- `Jobs/`: el motor de trabajos (ver `Docs/Dev/Trabajos-en-segundo-plano.md`).
- `Service` **no referencia `KNote.Ai`**: lo que necesita de la IA lo recibe del host en el `IKntService`
  (`EmbeddingGenerators`, `IndexRefresher`, `DocumentReader`, `JobHost`), que cada host fija en un único punto
  (`Store.AddServiceRef` en `ClientWin`; `KntAddServices` y los trabajos en `Server`).

## Autorización por comando

- Cada comando declara su rol mínimo con `[KntAuthorize(rol)]` o `[KntAllowAnonymous]` (`Model/KntAuthorization.cs`; roles
  jerárquicos `EnumRoles` `Guest < Staff < ProjectManager < Admin`, leídos de `User.RoleDefinition` con `KntRoles`).
  **Un comando sin atributo se deniega.** Un comando nuevo necesita su atributo **y su fila en
  `Tests/ServiceTests/CommandAuthorizationMatrixTests`** (falla hasta que la tenga).
- `ExecuteCommand` lo comprueba contra el rol de `UserIdentityName` en el repositorio (`GetCurrentUserAsync`/
  `GetCurrentUserRoleAsync`, cacheado; `ResetCurrentUser` lo olvida) **solo si `EnforceAuthorization` está activo**: lo activa
  `ServiceRef` (`ClientWin`); el `Server` lo deja apagado y usa sus `[Authorize]`, salvo en los endpoints que ejecutan
  herramientas o acciones de la IA. Denegado: `Result` con `NotAuthorized = true`.
- Como el `Server` no aplica estos roles, **un comando cuyo resultado depende del rol lo comprueba él mismo**
  (`GetCurrentUserRoleAsync`; p. ej. «Repository changes» deja fuera la estructura a quien no es ProjectManager).
- **`KntAuthorizationBypass`** (`Core`, `internal`, `AsyncLocal`, motivo en el log): solo dentro de un comando ya autorizado y
  para operaciones concretas (crear el tipo, los atributos y la carpeta de las notas del sistema; escribir notas protegidas en
  nombre de un Staff). Solo omite la comprobación de rol y la regla de guardado de las notas protegidas, no la validación ni los
  eventos, y solo mientras dura el `using`.
- Detalle (registro, roles de los usuarios nuevos, cuentas): `Docs/Dev/Autorizacion-y-cuentas.md`.

## Únicos puntos y reglas al escribir un comando

- **Guardar una nota existente**: `KntNotesSaveAsyncCommand` (la Web, `ClientWin` y el asistente). Decide la fecha de
  modificación **comparando con lo guardado** (`Model/Core/NoteChangeRules`), no con `IsDirty` (que solo decide *si* se guarda).
- **Historial**: `Core/KntHistory`, en la **misma transacción** que el cambio (si no se puede anotar, no se guarda). Un comando
  nuevo que cambie una parte de una nota (tarea, recurso, alarma, relación) tiene que pasar su fila; uno que cambie la
  estructura (carpetas, tipos, atributos, usuarios, ajustes) tiene que anotarlo, **nunca con una contraseña ni un hash**. Ver
  `Docs/Dev/Historial.md`.
- **Índice semántico**: un comando nuevo que cambie lo que se indexa de una nota (sus datos, recursos, tareas, o el nombre de su
  carpeta, tipo o atributos) tiene que marcarla (`KntSemanticIndexer.MarkStaleAsync`); un fallo al marcar no hace fallar el
  guardado. La búsqueda nunca indexa: pide la puesta al día al host. Ver `Docs/Dev/Atlas-busqueda.md`.
- **Recursos**: `GetResourcesAsync` (y `GetExtendedAsync`) no leen los ficheros (en una red lenta bloqueaban `ClientWin`): un uso
  nuevo del contenido tiene que leerlo él. El nombre es único en su nota y lo comprueba `KntNotesSaveResourceAsyncCommand`.
- **Notas protegidas** (`KntAtlasNotes.ProtectedNoteTypeNames`: perfil, glosario, instrucciones, consultas de prueba, relevancia):
  solo las guardan, borran, mueven o reetiquetan ProjectManager y Admin, **también con la autorización apagada**; lo comprueban el
  guardado, los borrados y los `Patch*` (`KntAtlasNotes.CanWriteAsync`). Un comando nuevo que escriba notas, igual.
- **Notas del sistema** (`KntSystemNotes`, `internal`): las crean y las encuentran sus funciones, con la creación serializada por
  base de datos (`FindOrCreateAsync`); con varias carpetas del mismo nombre se usa la más antigua. Todo por los servicios de cada
  dominio, nunca por el repositorio.
- **Base de conocimiento**: una ficha se prepara (sin IA), la escribe `Ai/` en minutos y se guarda; al guardar se comprueba otra vez todo lo
  que una persona pudo cambiar. Lo que se compara con las notas usa `ReadSince`, no `Date`. Las listas que escriben a la vez un trabajo y
  las personas (candidatas, términos propuestos), siempre con `KntAiValues.UpdateAsync` (condicional, con reintento). Ver
  `Docs/Dev/Atlas-conocimiento.md`.
- **Alarmas que vencen**: se consumen con una actualización condicional (`ConsumeDueMessagesAsync`): cada alarma la recibe un
  solo consumidor aunque consulten a la vez la Web, el `Server` y `ClientWin`. Ver `Docs/Dev/Notas.md`.
- **Texto de la IA**: `TextLineEndings.ToCrLf` antes de guardarlo (regla del `CLAUDE.md` raíz).

## Usuarios y secretos

- Perfil y contraseña (`GetProfileAsync`/`SaveProfileAsync`/`ChangePasswordAsync`): **siempre del usuario actual**
  (`UserIdentityName`), nunca de un id que llegue de fuera; un email nuevo pide la contraseña actual.
- Toda contraseña nueva pasa por `KntPasswordPolicy` (`Model`); el hash y su comprobación solo en `Core/KntPasswordHasher`.
- `KntServiceBase` escribe el `Param` de cada comando en el log de Trace: **un parámetro con una contraseña o una clave es una
  clase con un `ToString()` que no la muestra** (`KntSetPasswordParam`…), nunca una tupla.
- `SystemValues`: las claves de `KntSystemValueProtectedKeys` (identidad del repositorio y `DB_VERSION`, ámbito `AI`, ámbito
  `JOBS`) no las tocan los comandos genéricos; cada una tiene su comando.
- Identidad del repositorio: `KntSchemaUpdater` añade `DB_REPOSITORYID`/`DB_REPOSITORYNAME` si faltan (con el
  `RepositoryRef.Name` con que se abre o `GetDefaultName()`), no `Seed()` (su `HasData` se construye una vez por proceso); se
  leen sin sesión (`GetRepositoryInfoAsync`) y el nombre solo cambia con `SaveRepositoryNameAsync` (Admin).

## Tests

Servicio con repositorio real en `Tests/ServiceTests`; reglas puras de `Model/Core` en `Tests/<Regla>Tests`; paridad Dapper/EF
en `Tests/RepositoryParityTests`. Los de IA usan un generador de embeddings falso y determinista
(`Tests/Helpers/FakeEmbeddingGenerators`, 1024 dimensiones: con menos, textos sin relación salían parecidos).
