# CLAUDE.md

Guía de `ClientWin.Tests`: MSTest, parte de `KNote.slnx`, que referencia `ClientWin.csproj` directamente. La arquitectura del proyecto
bajo test está en `ClientWin/CLAUDE.md`. Los smoke tests con modelos reales y las medidas están en `Docs/Dev/Pruebas-IA-y-medidas.md`.

```powershell
dotnet test ClientWin.Tests/KNote.ClientWin.Tests.csproj --filter "TestCategory!=RequiresRealAiProvider"
```

## Fakes hechos a mano, sin frameworks de mocking

- No hay Moq ni NSubstitute. Cada interfaz que hay que doblar tiene un `internal class FakeXxx : IXxx` en `Fakes/` con:
  - **delegados `Func<...>` asignables** (`...Impl`), solo para los miembros que necesita un test;
  - **todo lo demás lanza `NotSupportedException`**, para que un miembro no configurado falle alto y claro en vez de devolver un valor por
    defecto.

  ```csharp
  public Func<Guid, Task<Result<NoteExtendedDto>>>? GetExtendedAsyncImpl { get; set; }
  public Task<Result<NoteExtendedDto>> GetExtendedAsync(Guid noteId) =>
      (GetExtendedAsyncImpl ?? throw new NotSupportedException($"{nameof(GetExtendedAsync)} not configured for this test"))(noteId);
  ```

  **Al añadir un miembro a un fake, sigue el patrón**: no cambies el `throw` por una implementación fija.
- `FakeKntService` compone los fakes por dominio (`NotesFake`, `UsersFake`, `AiSessionsFake`…). `FakeChatRoomConnection` sustituye al hub:
  responde con `InvokeImpl` y lanza los callbacks con `Raise`. `FakeChatClient` sustituye a `IChatClient`. `FakeSecretProtector` sustituye
  a DPAPI.
- **Un `Ctrl` bajo test** se monta con:
  - un `Store` real;
  - `Fakes/TestFactoryViews`, con la vista fake registrada;
  - el `IKntService` (normalmente `FakeKntService`) pasado explícitamente al método que lo pida (`LoadModelById(service, id)`), nunca un
    servicio ambiente.

  Para que `Store.DefaultFolderWithServiceRef.ServiceRef.Service` sea un fake sin abrir una BD, usa
  `TestServiceRefFactory.CreateWithFakeService(fakeService)`.

## Roles

- Un `Store` nuevo no tiene roles: es un Guest.
  - En los tests que **no** van de seguridad, `TestStoreFactory.GrantAdmin(store, servicios...)`.
  - En los que sí, `store.Security.SetRepositoryRole(service, rol)`.
- `Store.AccessDeniedNotifier` es `null` fuera de la app, así que una denegación no abre un `MessageBox` que bloquee los tests. Para
  comprobar el aviso: `store.AccessDeniedNotifier = notified.Add`.
- Las matrices de roles se comprueban por reflexión: `ControllerAuthorizationMatrixTests` aquí y `CommandAuthorizationMatrixTests` en
  `Tests/`. **Un caso de uso o un comando nuevo las hace fallar hasta que se decide su rol en ellas.**

## Configuración: nunca la del usuario

- **Ningún test escribe en `%LocalAppData%\KNote`**:
  - los ficheros de configuración van a un directorio temporal propio;
  - los tests no llaman a `Store.SaveConfig()`, y los `Ctrl` con `SaveSettings` lo sustituyen;
  - `TestAssemblySetup` (`[AssemblyInitialize]`) pone `KNOTE_USER_DATA_PATH` en una carpeta temporal antes de cualquier test, así que un
    `SaveConfig()` que se escape escribe ahí. Sin esto, la suite sobrescribió dos veces la configuración real del propietario, con su
    `.bak`;
  - `TheUserDataFolder_IsNotTheRealOne` lo comprueba: no lo quites.
- `Fixtures/KNoteData.v1.config` es un fichero del formato antiguo **con datos sintéticos**. Nunca copies aquí el de un usuario: lleva
  secretos.
- `DpapiSecretProtector` y `StoreConfigPersistenceTests` usan DPAPI real (solo Windows).

## IA

- **Capa 1** (sin red, corre siempre):
  - `AiChatClientFactory` y `KNoteAiTools` viven en `KNote.Ai`, pero sus tests están aquí, junto a los fakes de servicio;
  - los métodos `private` de `KNoteAiTools` se invocan **por reflexión**: no ensanches su visibilidad para testear;
  - los seams de test son `internal` (`KNoteAIAssistantCtrl.SetChatClientForTesting`, `AiChatClientFactory.ResolveApiKey`), con
    `InternalsVisibleTo`;
  - **`KNoteAIAssistantCtrlTests` protege el rollback del turno huérfano**: si `IChatClient` lanza, no queda un mensaje de usuario sin
    respuesta. Fue un bug real;
  - abrir la nota que crea `create_task` (`KNoteAiToolsHost`, que muestra un `Form` real) no se puede automatizar: verifícalo a mano si
    tocas esa parte.
- **Capa 2** (`[TestCategory("RequiresRealAiProvider")]`):
  - hace llamadas reales y cuesta dinero, así que **no corre por defecto**;
  - pásala **después de subir de versión** un paquete de IA en `Ai/KNote.Ai.csproj`;
  - con OpenAI, pruébala con un modelo que razona y con otro que no;
  - OpenAI va por la Responses API, sin `reasoning_effort` y con `store=false`: no lo cambies sin leer el motivo en
    `Pruebas-IA-y-medidas.md`.
- **Claves y modelos**:
  - `Helpers/AiTestConfig` usa la precedencia de producción: primero la configuración o los user-secrets, después la variable de entorno;
  - sin credenciales, el test queda `Inconclusive`, nunca falla ni pasa en falso;
  - **nunca pongas secretos en el repositorio**: `appsettings.json` solo tiene marcadores vacíos.
- **Medidas y smoke tests de recursos**: filtra siempre por nombre (`--filter "FullyQualifiedName~..."`), nunca por toda la categoría, que
  llamaría también a los proveedores de pago. Corren contra una **copia** y dejan los resultados **fuera del repositorio**.
