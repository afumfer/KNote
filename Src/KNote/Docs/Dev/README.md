# Documentación de detalle para desarrollar en KNote

Estos documentos no se cargan solos en una sesión de Claude Code: los `CLAUDE.md` los citan con «léelo antes de tocar…».
Están organizados por funcionalidad, no por proyecto: una funcionalidad cruza `Model`, `Service`, `Server`, `Client` y `ClientWin`.

| Documento | Léelo antes de tocar |
|---|---|
| `Autorizacion-y-cuentas.md` | roles, `[KntAuthorize]`, usuarios, contraseñas, tokens, sesión por repositorio |
| `Notas.md` | guardar una nota, fecha de modificación, recursos, HTML, Mermaid, citas, alarmas, tareas, notas trazadas, tipos del sistema (`@`) |
| `Historial.md` | `KLogs`, historial de notas y estructura, versiones, restaurar, borradas, «Repository changes» |
| `Trabajos-en-segundo-plano.md` | el motor de trabajos, sus hosts, el panel «Background jobs», el mantenimiento |
| `Atlas-busqueda.md` | índice semántico, búsqueda por significado, notas parecidas, evaluación |
| `Atlas-asistente.md` | `KNote.Ai`, sesiones, contexto, herramientas y acciones del asistente, higiene del repositorio, adjuntos, Internet |
| `Atlas-documentos-y-resumenes.md` | fotos y documentos, resumen y traducción, ruido, selección, resumen de un periodo |
| `Atlas-conocimiento.md` | extracción de conocimiento, fichas de la base de conocimiento, candidatas, términos propuestos para el glosario |
| `Chat-room.md` | el chat room (servicio, hub, las dos apps) |
| `KNote-Local.md` | KNote Local en el `Server` y en la Web |
| `Web-UI.md` | detalle de la UI de `Client` con Radzen |
| `ClientWin-UI.md` | detalle de la UI de `ClientWin` (DPI, modo oscuro, WebView2, informes) |
| `Localizacion.md` | los idiomas de la interfaz, los `Resources\XxxTexts.resx`, qué se queda en inglés |
| `Pruebas-IA-y-medidas.md` | smoke tests con modelos reales, modelos locales grandes en Ollama y medidas contra copias de repositorios |

Convenciones: en español, como los `CLAUDE.md` (el código y sus nombres, en inglés); CR LF. Solo reglas, «dónde» y motivos que evitan
repetir lo descartado: la historia de cada entrega está en git y en las especificaciones de `C:\Dev\KNote-Atlas`.
