# 04 · Accesibilidad y contenido

## Accesibilidad

- Objetivo mínimo de contraste: WCAG AA, 4.5:1 para texto normal y 3:1 para texto grande y elementos no textuales esenciales.
- Todo control interactivo debe ser accesible con teclado.
- Orden de tabulación coincide con lectura visual.
- El foco de 2 px siempre permanece visible.
- Atajos y accelerators deben mostrarse en tooltips cuando existan.
- IconButton requiere nombre accesible y tooltip.
- Las actualizaciones de progreso se anuncian con moderación; no anunciar cada cambio porcentual.
- El estado de una pista incluye texto además de color e icono.
- Respetar alto contraste, tamaño de texto, reducción de movimiento y configuración de animación del sistema.
- Área objetivo mínima recomendada: 32×32 px; 40×40 px para acciones prominentes.

## Teclado

| Acción | Comportamiento sugerido |
|---|---|
| Ctrl+L | Enfocar entrada de enlace/búsqueda |
| Ctrl+O | Importar CSV |
| Ctrl+, | Abrir Configuración |
| Space | Pausar/reanudar cuando el control tiene foco |
| Delete | Quitar pista seleccionada con confirmación cuando aplique |
| F6 | Rotar entre navegación, contenido y panel de detalles |
| Esc | Cerrar overlay; no cancelar descargas directamente |

Los atajos deben validarse contra convenciones WinUI y localización antes de implementarse.

## Voz y tono

- Directo, tranquilo y operativo.
- Usar verbos al inicio de acciones: `Analizar`, `Reintentar`, `Abrir carpeta`.
- Evitar jerga interna de yt-dlp/FFmpeg salvo en detalles técnicos.
- No responsabilizar al usuario por un error.
- Indicar consecuencias antes de una acción destructiva.

## Convenciones de texto

- Sentence case en títulos y botones.
- Puntos suspensivos solo cuando la acción abre otro paso: `Examinar…`.
- Los botones expresan resultado, no respuestas ambiguas como `Sí` o `Aceptar`.
- Porcentajes sin decimales por defecto.
- Velocidad: `8.2 MB/s`; ETA: `00:18`; duración: `5:08`.
- Fechas y unidades respetan la configuración regional del sistema.
- Las rutas se pueden copiar y muestran tooltip con el valor completo si se truncan.

## Plantilla de error

- Título: problema en lenguaje cotidiano.
- Cuerpo: causa probable o impacto.
- Primaria: recuperación más segura.
- Secundaria: alternativa o copia de detalles.
- Enlace: configuración o ayuda relacionada.
- Detalle técnico: comando, salida saneada y timestamp; nunca cookies ni secretos.

## Privacidad

- Nunca mostrar ni copiar contenido de cookies en mensajes o telemetría.
- Sanitizar rutas personales al exportar diagnósticos cuando sea posible.
- Pedir consentimiento antes de abrir URLs externas.
- Historial, logs y configuración permanecen locales salvo decisión explícita futura.
