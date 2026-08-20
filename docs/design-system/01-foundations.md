# 01 · Fundamentos

## Color semántico

No se deben usar valores hexadecimales directamente en vistas o componentes. Toda referencia pasa por un token semántico.

| Token conceptual | Oscuro | Uso |
|---|---:|---|
| `Canvas` | `#090C13` | Fondo raíz de la ventana |
| `Surface1` | `#0E1420` | Navegación y regiones principales |
| `Surface2` | `#121925` | Controles, filas y tarjetas |
| `Surface3` | `#172131` | Hover, selección secundaria y overlays |
| `Stroke` | `#2B3545` | Divisores y contornos |
| `TextPrimary` | `#F3F5F7` | Títulos y contenido principal |
| `TextSecondary` | `#9AA4B2` | Descripciones y metadatos |
| `ActionPrimary` | `#8B5CF6` | Acción primaria, selección y foco |
| `DataProgress` | `#22C7E8` | Progreso, velocidad, ETA y datos activos |
| `StatusSuccess` | `#36D68A` | Finalización y validación correcta |
| `StatusWarning` | `#F4B860` | Revisión necesaria o riesgo no bloqueante |
| `StatusError` | `#FF665C` | Fallo y acción destructiva confirmada |

Reglas:

- El violeta comunica intención del usuario; el cian comunica actividad del sistema.
- El verde confirma éxito y nunca se usa como decoración.
- Advertencia y error deben estar confinados al elemento o mensaje afectado.
- Un estado nunca depende solo del color: debe incluir texto, icono o ambos.
- Distribución visual objetivo: 70% neutros oscuros, 20% superficies, 7% violeta, 2% cian y 1% estados.

## Tipografía

Familia: **Segoe UI Variable** con fallback al recurso tipográfico del sistema.

| Rol | Tamaño | Peso | Uso |
|---|---:|---:|---|
| Display | 28 px | Semibold | Título principal de vista |
| Title | 20 px | Semibold | Sección o diálogo |
| Subtitle | 16 px | Semibold | Grupo y encabezado de tarjeta |
| Body | 14 px | Regular | Controles y contenido |
| Caption | 12 px | Regular | Metadatos, ayuda y timestamps |
| Numeric | 14 px | Semibold | Porcentajes, velocidad y ETA |

- Usar cifras tabulares cuando columnas o datos cambien durante una descarga.
- Máximo dos pesos visibles dentro de una misma región.
- Evitar mayúsculas completas excepto etiquetas breves de columna.

## Espaciado y geometría

- Unidad mínima: 4 px.
- Ritmo preferido: 8 px.
- Escala permitida: 4, 8, 12, 16, 24, 32 y 48 px.
- Radio de control: 6 px.
- Radio de contenedor: 8 px.
- Radio de diálogo: 12 px.
- Iconos: 16 px auxiliares, 20 px por defecto, 24 px prominentes.
- Altura compacta: 32 px; predeterminada: 36 px; prominente: 40 px.
- Ancho de navegación expandida: 184–208 px; compacta: 48 px.
- Contenido principal: padding de 24 px; 32 px en ventanas amplias.

## Bordes, elevación y materiales

- `Rest`: superficie base, borde de 1 px, sin sombra.
- `Raised`: panel interactivo, borde de 1 px y sombra muy sutil.
- `Overlay`: menú o flyout, separación tonal y sombra controlada.
- `Dialog`: overlay atenuado, borde de 1 px y elevación máxima del sistema.
- Mica puede usarse en fondo de ventana o title bar cuando el sistema lo permita.
- Acrylic se reserva para overlays nativos; no debe reducir legibilidad.
- La jerarquía nace del contraste de superficies, no del brillo.

## Movimiento

| Token | Duración | Uso |
|---|---:|---|
| Fast | 100 ms | Hover y pressed |
| Default | 167 ms | Cambios de estado y selección |
| Deliberate | 250 ms | Paneles, flyouts y transiciones de vista |

- Usar easing estándar de Fluent.
- El progreso es continuo y no reinicia visualmente al cambiar de descarga a conversión.
- Respetar la preferencia del sistema para reducir animaciones.
- No animar decorativamente superficies, fondos o estados estables.

## Densidad y adaptación

- Diseño base: escritorio, ventana objetivo 1280×800.
- Tamaño mínimo recomendado: 960×640.
- Bajo 1080 px de ancho, NavigationView pasa a modo compacto y los paneles laterales se convierten en overlays.
- Las tablas conservan título y estado; metadatos secundarios pueden colapsarse.
- Nunca truncar porcentaje, estado ni acción de recuperación.
