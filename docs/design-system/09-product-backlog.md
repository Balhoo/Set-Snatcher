# 09 · Backlog de migración

Este backlog está ordenado por dependencias. Los IDs se conservarán al crear issues en GitHub.

## Épica E0 · Gobierno y arquitectura

### SS-001 · Crear ADR de migración paralela

**Criterios de aceptación**

- Registra alcance, alternativa descartada y condición de sustitución.
- Enlaza PF-011 y la matriz de paridad.
- Define ubicación de la aplicación heredada durante la transición.

### SS-002 · Inventariar comandos y datos sensibles

- Documenta argumentos de yt-dlp/FFmpeg por formato.
- Identifica cookies, rutas, URLs y logs sensibles.
- Define política de redacción y exportación diagnóstica.

### SS-003 · Elegir dependencias base

- Fija .NET, Windows App SDK estable y SDK de Windows.
- Decide librería MVVM mediante ADR.
- No incorpora paquetes Preview/Experimental.

## Épica E1 · Solución y design system

### SS-010 · Crear solución WinUI 3 empaquetada

- Compila en x64 Debug y Release.
- Incluye proyecto de aplicación, dominio, infraestructura y pruebas.
- Declara Windows 11 como mínimo de producto.

### SS-011 · Implementar tokens Pulse Fluent

- ResourceDictionaries separados por color, brush, tipografía y métrica.
- Ninguna vista usa hexadecimales ni medidas visuales no justificadas.
- ThemeResource preparado para alto contraste y tema futuro.

### SS-012 · Crear galería interna de componentes

- Presenta todos los controles y estados de `02-components.md`.
- Permite verificar foco, disabled, error y escalado.
- No depende de yt-dlp ni FFmpeg.
- Reproduce los controles, densidad y estados de las referencias canónicas.

### SS-013 · Implementar shell y NavigationView

- Cola, CSV, Configuración y Ayuda navegables.
- Historial marcado como posterior al MVP.
- Layout válido entre 960×640 y 1280×800, a 100–200%.
- Comparación visual aprobada contra VR-01–03 y `10-visual-conformance.md`.

## Épica E2 · Dominio y persistencia

### SS-020 · Modelar sesión, pista y estados

- Implementa estados definidos en `05-winui3-mapping.md`.
- Las transiciones inválidas se rechazan y prueban.
- Los modelos no dependen de controles WinUI.

### SS-021 · Implementar configuración JSON versionada

- `schemaVersion`, valores predeterminados y migración.
- Escritura atómica y recuperación ante archivo corrupto.
- Cookies no se incluyen en exportaciones diagnósticas.

### SS-022 · Implementar snapshot de sesión

- Restaura una cola no terminada sin iniciar procesos automáticamente.
- Distingue tareas interrumpidas, fallidas y completadas.
- Permite descartar el snapshot.

### SS-023 · Portar reglas de nombres DJ

**Estado:** diferida y bloqueada por PF-023.

- Primero se aprueba un contrato de transformaciones y precedencia.
- Después, la suite actual y un corpus adicional pasan sin regresiones.
- Maneja Unicode y nombres reservados de Windows.
- No bloquea la candidata de prueba de hoy, pero sí el retiro definitivo de Python.

## Épica E3 · Herramientas y procesos

### SS-030 · Servicio de detección de herramientas

- Detecta ruta, versión y disponibilidad de yt-dlp/FFmpeg.
- No bloquea el hilo de UI.
- Expone error accionable cuando falta una herramienta.

### SS-031 · Manifiesto e instalación de herramientas

- Define fuente oficial, versión y SHA-256.
- Verifica integridad antes de reemplazar ejecutables.
- Requiere consentimiento antes de descargar o actualizar.

### SS-032 · Constructor seguro de comandos

- Usa listas de argumentos, no cadenas concatenadas.
- Pruebas cubren espacios, Unicode y caracteres especiales.
- Los logs ocultan cookies y datos sensibles.

### SS-033 · Parser de progreso

- Produce fase, porcentaje opcional, bytes, velocidad y ETA.
- Tolera líneas desconocidas y cambios menores de salida.
- Se prueba con capturas reales y errores.

### SS-034 · Coordinador de trabajos

- Descarga y conversión estrictamente secuenciales, con un único trabajo activo.
- Cancelación mediante `CancellationToken`.
- Pausa cooperativa con estado `Pausando…` y límites seguros.

## Épica E4 · Flujo principal

### SS-040 · Cola vacía y entrada

- Implementa estado vacío aprobado.
- Ctrl+L enfoca entrada; Ctrl+O abre CSV.
- Analizar no duplica solicitudes.

### SS-041 · Análisis y resolución

- URL, playlist y búsqueda producen filas editables.
- Error ofrece reintento, detalles saneados y configuración.
- El proceso es cancelable cuando sea seguro.

### SS-042 · Cola preparada

- Permite quitar, reordenar y modificar opciones por pista.
- Muestra cantidad y advertencias.
- La acción primaria indica el número de descargas.

### SS-043 · Descarga y conversión activas

- Cada fila muestra fase y datos disponibles.
- Pausar, reanudar y cancelar cumplen PF-017.
- Narrator recibe actualizaciones moderadas.

### SS-044 · Resultado de sesión

- Resume completadas, fallidas y canceladas.
- Permite abrir carpeta y reintentar fallidas.
- Guarda log y snapshot final saneados.

## Épica E5 · CSV y configuración

### SS-050 · Importación y validación CSV

- Detecta columnas conocidas sin iniciar descargas.
- Presenta filas válidas, advertencias y errores.
- Confirma el número exacto que se añadirá.

### SS-051 · Pantalla Configuración

- Herramientas, descarga, conversión, metadatos, búsqueda DJ y privacidad.
- Valida antes de guardar.
- Indica qué cambios aplican solo a futuras tareas.

### SS-052 · Ayuda y diagnóstico

- Explica herramientas, CSV, cookies y reglas DJ.
- Copia/exporta diagnóstico saneado.
- No contiene secretos ni rutas completas por defecto.

## Épica E6 · Calidad y entrega

### SS-060 · Accesibilidad

- Navegación completa con teclado y Narrator.
- Contraste AA, foco visible y alto contraste.
- Estados no dependen solo del color.

### SS-061 · Matriz de escalado y ventanas

- Valida 100%, 125%, 150% y 200%.
- Valida 960×640 y 1280×800.
- Rutas y títulos largos no ocultan acciones críticas.
- Incluye capturas comparativas obligatorias según el contrato de fidelidad visual.

### SS-061A · Validación de regresión visual

- Define capturas estables de las pantallas canónicas con datos deterministas.
- Compara arquitectura, densidad, tokens y estados contra VR-01–03.
- Toda diferencia intencional enlaza una decisión aprobada.

### SS-062 · Pruebas de integración

- Cubre herramientas ausentes, red fallida, Unicode, cancelación y archivos corruptos.
- Los tests no descargan contenido protegido ni dependen de servicios reales en CI.

### SS-063 · Empaquetado MSIX

- Instala, actualiza y desinstala limpiamente.
- Declara capacidades mínimas.
- Documenta firma y canal de distribución.

### SS-064 · Release candidata y paridad

- Matriz FP validada.
- Tres sesiones reales de prueba completadas.
- Rollback a la versión Python documentado.

## Secuencia de hitos

1. **M0 — Arquitectura aprobada:** SS-001–003.
2. **M1 — Galería Pulse Fluent:** SS-010–013.
3. **M2 — Motor probado sin UI:** SS-020–034.
4. **M3 — Flujo principal usable:** SS-040–044.
5. **M4 — MVP completo:** SS-050–052.
6. **M5 — Release candidata:** SS-060–064.
