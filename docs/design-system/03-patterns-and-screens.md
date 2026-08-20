# 03 · Patrones y pantallas

## Arquitectura de información

| Destino | Propósito | Acción primaria |
|---|---|---|
| Cola | Preparar y ejecutar la sesión actual | Analizar / Iniciar descargas |
| Importar CSV | Ingresar y validar pistas masivamente | Añadir pistas |
| Historial | Consultar y reutilizar sesiones | Abrir carpeta |
| Configuración | Ajustar herramientas y procesamiento | Guardar cambios |
| Ayuda | Resolver dudas y problemas | Contextual |

## Cola: máquina de estados

`Vacía → Analizando → Preparada → Descargando ↔ Pausada → Completada`

Ramas recuperables: `Analizando → Error`, `Descargando → Error por pista`, `Descargando → Cancelada`.

### Vacía

- Título: `Prepara tu primer set`.
- Acciones: añadir enlace e importar CSV.
- Mostrar disponibilidad de yt-dlp y FFmpeg sin dominar la vista.

### Analizando

- Mantener visible el origen ingresado.
- Deshabilitar envíos duplicados.
- Progreso indeterminado con texto `Analizando enlace…`.
- Permitir cancelar solo si la operación puede interrumpirse de forma segura.

### Preparada

- Mostrar cantidad total y posibles advertencias.
- Permitir reordenar, eliminar y editar opciones por pista.
- La acción principal indica el alcance: `Iniciar 4 descargas`.

### En curso

- Encabezado: `Descargando 2 de 4`.
- `Pausar` y `Cancelar` reemplazan la acción de inicio.
- Cada fila comunica fase, porcentaje, velocidad y ETA cuando existan.
- Una pista completada permanece visible y estable.

### Completada

- Resumen de completadas, omitidas y fallidas.
- Acción primaria: `Abrir carpeta`.
- Acciones secundarias: reintentar fallidas, duplicar sesión o iniciar una nueva.

## Importar CSV

1. Selección o arrastre del archivo.
2. Lectura y detección de columnas.
3. Vista previa con filas válidas y filas que requieren revisión.
4. Corrección o exclusión de errores.
5. Confirmación explícita del número de pistas que se agregarán.

- El archivo no inicia descargas automáticamente.
- La validación diferencia error bloqueante de advertencia recuperable.
- La plantilla descargable documenta columnas admitidas y ejemplos.

## Historial

- Lista de sesiones con búsqueda, estado y rango de fechas.
- Seleccionar una sesión abre un panel de detalles sin abandonar el contexto.
- Detalle mínimo: fecha, carpeta, formato, pistas y resultado.
- `Duplicar sesión` crea una cola editable y nunca inicia descargas.
- Si el historial aún no está soportado por persistencia, la pantalla queda fuera del MVP y se registra como fase posterior.

## Configuración

Grupos:

- Herramientas: yt-dlp y FFmpeg, ruta, versión y comprobación.
- Descargas: carpeta, procesamiento secuencial fijo, demora y carpetas por sesión.
- Conversión: formato, calidad, normalización y originales.
- Metadatos: artista, título y portada.
- Búsqueda DJ: fuente, prioridad Extended/Official/Ambas y alcance CSV/URLs.
- Privacidad: cookies y datos locales con advertencias claras.

Los cambios se guardan explícitamente. Si una preferencia afecta solo a próximas tareas, debe indicarse mediante InfoBar.

## Errores

Todo error debe responder:

1. ¿Qué ocurrió?
2. ¿Qué quedó afectado?
3. ¿Qué puede hacer el usuario ahora?
4. ¿Dónde están los detalles técnicos?

Ejemplo:

- Título: `No se pudo analizar el enlace`.
- Explicación: `Comprueba la conexión o actualiza yt-dlp e inténtalo de nuevo.`
- Primaria: `Reintentar`.
- Secundarias: `Copiar detalles`, `Abrir configuración`.
- Los detalles técnicos permanecen en un Expander.

## Cancelación y cierre

- Cancelar una tarea activa requiere ContentDialog si puede perder trabajo.
- Foco inicial en `Seguir descargando`.
- El diálogo explica qué se conserva.
- Cerrar la ventana con descargas activas utiliza el mismo contrato.

## Ventanas y adaptación

- 1280×800: navegación expandida, tabla completa y panel lateral.
- 960–1279 px: navegación compacta y panel lateral superpuesto.
- Bajo 960×640: ventana soportada con scroll, pero se recomienda advertir el mínimo.
- Escalado: validar 100%, 125%, 150% y 200%.
