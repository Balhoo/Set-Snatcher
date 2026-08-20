# 02 · Componentes

Todo componente debe implementar `Rest`, `Hover`, `Pressed`, `Focus`, `Disabled` y, cuando aplique, `Loading`, `Success`, `Warning` y `Error`.

## Botones

### Primary button

- Una acción primaria por vista o diálogo.
- Fondo `ActionPrimary`; texto de alto contraste.
- Altura 36 px por defecto; 40 px para la acción final de una vista.
- El foco es un contorno visible de 2 px, independiente del hover.
- No usar para cancelar, cerrar, copiar o abrir menús.

### Secondary button

- Fondo neutro, borde `Stroke`.
- Para alternativas válidas: `Importar CSV`, `Comprobar`, `Copiar detalles`.

### Subtle e icon button

- Sin énfasis en reposo; superficie visible en hover/pressed.
- IconButton: 32×32 px mínimo y tooltip obligatorio.
- Overflow utiliza el icono Fluent `MoreHorizontal`.

### Destructive action

- Coral solo cuando el usuario ya está en un contexto de confirmación destructiva.
- La acción segura conserva la prominencia inicial y el foco predeterminado.

## Entradas

- Etiqueta persistente encima del control; placeholder no reemplaza la etiqueta.
- Texto de ayuda debajo cuando la expectativa no sea obvia.
- Error local con borde coral, icono y mensaje accionable.
- TextBox y SearchBox: 36 px de alto.
- Path picker: TextBox + botón de exploración; permite copiar la ruta.
- NumberBox: límites visibles mediante ayuda o validación.
- ComboBox: selección actual legible sin abrir el control.

## Selección

- CheckBox: selección múltiple o preferencia independiente.
- RadioButton: elección exclusiva en grupos pequeños.
- ToggleSwitch: preferencia binaria con efecto inmediato o claramente explicado.
- Chips segmentados: filtros compactos; no sustituyen RadioButton en formularios largos.
- El estado seleccionado usa violeta; el cian no se usa para selección.

## Navegación

- NavigationView es el patrón raíz.
- Elemento seleccionado: rail violeta de 2–3 px, superficie tintada y texto primario.
- Configuración y Ayuda permanecen anclados al final.
- El contenido de la barra de título debe ser compatible con arrastre de ventana.
- Breadcrumb solo aparece cuando existe jerarquía real, como carpeta de salida.

## Feedback

### ProgressBar y ProgressRing

- Cian para actividad determinada e indeterminada.
- Mostrar porcentaje cuando sea calculable.
- Para tareas por pista, el progreso vive en la fila; un resumen global puede aparecer en el encabezado.
- `ProgressRing` se usa solo cuando el espacio es reducido o no hay avance cuantificable.

### Badges

| Estado | Color | Texto recomendado |
|---|---|---|
| Neutral | Neutro | En cola |
| Active | Cian | Descargando / Convirtiendo |
| Success | Verde | Completado |
| Warning | Ámbar | Requiere revisión |
| Error | Coral | Error de red / Fallida |

### InfoBar

- Información: contexto o consecuencia próxima.
- Éxito: confirmación útil; se cierra automáticamente solo si no contiene acciones.
- Advertencia: tarea viable con revisión.
- Error: explica qué ocurrió, impacto y recuperación.

## Fila de pista

Anatomía obligatoria:

1. Icono de tipo de medio, 32×32 px.
2. Título en Body/Semibold.
3. Fuente y duración en Caption.
4. Formato.
5. Estado textual.
6. Progreso y metadatos operativos cuando está activa.
7. Menú overflow.

Estados:

- `Default`: Surface1/2 y divisor.
- `Hover`: Surface3 sutil.
- `Selected`: tinte violeta y rail de selección.
- `Downloading`: barra cian, porcentaje, velocidad y ETA.
- `Converting`: conserva progreso; cambia etiqueta de fase.
- `Completed`: check verde y tamaño final.
- `Failed`: icono coral, causa corta y acción de reintento en menú o panel.

La fila completa no debe convertirse en botón si contiene acciones internas.

## Contenedores y overlays

- Card agrupa información inseparable; evitar una tarjeta por cada línea.
- Expander oculta detalle secundario, nunca la causa principal de un error.
- ContextMenu contiene acciones del elemento y mantiene el orden estable.
- Flyout sirve para selección breve o ayuda contextual.
- ContentDialog se reserva para decisiones bloqueantes o destructivas.
- Toast comunica resultados cuando la app está en segundo plano.

## Estado vacío

- Iconografía lineal y sobria; no usar personajes ni arte decorativo pesado.
- Título, explicación de una línea y una o dos rutas de inicio.
- Acción primaria: `Añadir enlace`; secundaria: `Importar CSV`.
