# 08 · Matriz de paridad funcional

La aplicación WinUI 3 no reemplaza a la versión Python hasta cumplir todos los elementos `P0` y los `P1` incluidos en el MVP.

| ID | Capacidad actual | Prioridad | Resultado objetivo WinUI 3 | Evidencia de paridad |
|---|---|---:|---|---|
| FP-001 | Ingresar URLs y búsquedas | P0 | Entrada única que analiza y crea filas editables | Prueba con URL, playlist y texto |
| FP-002 | YouTube y YouTube Music | P0 | Fuente configurable y consultas equivalentes | Pruebas unitarias de comandos |
| FP-003 | Prioridad Extended/Official/Ambas | P0 | Reglas preservadas como opción DJ | Fixtures de ranking |
| FP-004 | Formatos WAV, AIFF, FLAC, MP3 y AAC/M4A | P0 | Mismos formatos y extensiones | Pruebas por formato |
| FP-005 | yt-dlp y FFmpeg locales | P0 | Detección, versión y ejecución segura | Prueba con presentes/ausentes |
| FP-006 | Reglas de nombres DJ | BLOQUEADA | Diferida por PF-023; no se implementa ni se simula | Contrato y corpus por aprobar |
| FP-007 | Metadatos opcionales | P0 | Preferencia y argumentos equivalentes | Inspección de archivo resultante |
| FP-008 | Importación CSV Exportify | P0 | Vista previa, validación y adición a cola | Fixtures válidos e inválidos |
| FP-009 | Cookies de SoundCloud | P1 | Selector local, validación y manejo privado | Prueba sin exponer contenido |
| FP-010 | Carpeta de salida | P0 | Picker, persistencia y apertura | Prueba con rutas largas/Unicode |
| FP-011 | Pausa y reanudación | P0 | Pausa cooperativa documentada | Prueba de límites seguros |
| FP-012 | Cancelación | P0 | Cancelación por sesión y pista sin corrupción | Prueba durante cada fase |
| FP-013 | Progreso | P0 | Fase, porcentaje, velocidad y ETA si existen | Parser con salida capturada |
| FP-014 | Logs de sesión | P0 | Logs estructurados/saneados y exportables | Prueba de redacción de secretos |
| FP-015 | Configuración persistente | P0 | JSON versionado con migración | Prueba de round-trip y esquema |
| FP-016 | Evitar duplicados por URL | P0 | Normalización y deduplicación de cola | Prueba de URLs equivalentes |
| FP-017 | Delay entre descargas | P1 | Configurable y visible en coordinación | Prueba con reloj simulado |
| FP-018 | Subcarpeta por playlist/CSV | P1 | Regla previa al inicio, sin prompt tardío | Prueba de nombres inválidos |
| FP-019 | FAQ/ayuda | P1 | Ayuda contextual y diagnóstico | Revisión de contenido |
| FP-020 | Historial avanzado | P2 | Fuera del MVP | Decisión PF-014 |

## Criterio de sustitución

1. Todos los P0 están implementados y probados, y FP-006 deja de estar bloqueada.
2. No hay regresiones conocidas de seguridad o privacidad.
3. La versión WinUI 3 completa tres sesiones reales de prueba con formatos distintos.
4. La instalación MSIX, actualización y desinstalación se verifican en un equipo limpio.
5. La documentación de usuario y release está actualizada.
6. La versión Python se conserva etiquetada y recuperable durante al menos una entrega estable.
