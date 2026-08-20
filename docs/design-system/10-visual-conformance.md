# 10 · Contrato de fidelidad visual

Las láminas aprobadas son la referencia visual canónica de Set Snatcher. La implementación debe reproducir su arquitectura, densidad, jerarquía, color y comportamiento; no debe reinterpretarlas como un tema Fluent genérico.

## Referencias canónicas

| ID | Archivo | Pantallas cubiertas |
|---|---|---|
| VR-01 | `assets/pulse-fluent-main-flow.png` | Cola vacía, preparada y en curso |
| VR-02 | `assets/pulse-fluent-data-screens.png` | Importar CSV e Historial |
| VR-03 | `assets/pulse-fluent-settings-states.png` | Configuración, error recuperable y confirmación |

Las láminas de fundamentos y componentes explican el sistema; VR-01–03 definen cómo debe verse aplicado.

## Elementos bloqueados

Los siguientes rasgos no pueden cambiarse sin una nueva decisión aprobada:

1. Fondo carbón azulado y superficies oscuras estratificadas.
2. Barra de título integrada, sobria y de altura compacta.
3. NavigationView lateral con ancho, ritmo y distribución equivalentes.
4. Rail violeta delgado y fondo violeta sutil para la selección.
5. Violeta reservado a selección, foco y acciones primarias.
6. Cian reservado a progreso, información y datos activos.
7. Verde reservado a detección correcta y finalización.
8. Bordes fríos de 1 px y elevación muy discreta.
9. Tipografía Segoe UI Variable con la jerarquía aprobada.
10. Densidad de escritorio compacta: filas y controles no deben crecer hasta parecer una app táctil o web.
11. Iconografía Fluent outline, sin album art ni ilustración decorativa pesada.
12. Una acción primaria por vista o diálogo.

## Anatomía común de ventana

- Title bar: marca a la izquierda, contexto o comando central, controles de ventana a la derecha.
- Navegación: destinos principales arriba; Configuración y Ayuda anclados abajo.
- Contenido: margen exterior de 24 px y alineación a una cuadrícula de 8 px.
- Título de vista seguido de una descripción breve.
- Acciones finales alineadas abajo/derecha cuando el contenido lo permita.
- La ventana objetivo se valida primero en 1280×800 y luego se adapta sin alterar su identidad.

## Tolerancias de implementación

| Propiedad | Objetivo | Tolerancia |
|---|---:|---:|
| Ritmo base | 8 px | 0 px en tokens; ±2 px solo por métrica nativa |
| Padding principal | 24 px | ±4 px según ancho |
| NavigationView expandida | 184–208 px | Dentro del intervalo |
| Altura de control | 36 px | 32 px compacta / 40 px prominente |
| Radio de control | 6 px | ±1 px |
| Radio de contenedor | 8 px | ±1 px |
| Stroke | 1 px | Sin excepción decorativa |
| Icono por defecto | 20 px | 16 px auxiliar / 24 px prominente |
| Foco visible | 2 px | Sin ocultarlo por hover |

Una diferencia impuesta por accesibilidad o por el comportamiento nativo de WinUI 3 tiene prioridad, pero debe documentarse.

## Fidelidad por pantalla

### Cola

- Vacía: composición centrada, ilustración lineal, dos acciones y estado de herramientas discreto.
- Preparada: entrada/análisis arriba, chips debajo, tabla de pistas y acción final al pie.
- En curso: `Pausar` y `Cancelar` en encabezado; progreso por fila; sin botón redundante de inicio.

### Importar CSV

- Zona de arrastre dominante en la mitad superior.
- Vista previa tabular con resumen de válidas/revisión.
- InfoBar antes de acciones finales.
- Advertencias ámbar locales; filas válidas en verde.

### Historial

- Filtros arriba, tabla central y panel de detalle a la derecha.
- La selección usa borde/rail violeta, no un relleno brillante.
- Acciones del detalle apiladas con una sola primaria.

### Configuración

- Dos columnas de grupos con superficies apenas elevadas.
- InfoBar inmediatamente después del encabezado.
- Herramientas, Descargas, Conversión y Metadatos conservan el orden de la referencia.
- Acciones `Restablecer` y `Guardar cambios` al pie derecho.

### Error y confirmación

- El coral permanece confinado al error o acción destructiva.
- Error recuperable: título, explicación, detalles técnicos, acción primaria y alternativa.
- Confirmación: fondo atenuado, foco inicial en la acción segura y consecuencia explícita.

## Prohibiciones

- No usar fondos negros planos sin estratificación.
- No añadir neón, glow, bordes luminosos o gradientes saturados.
- No convertir todas las regiones en tarjetas flotantes.
- No usar violeta para progreso ni cian para selección.
- No usar verde en controles activados ordinarios.
- No aumentar radios hasta una estética de píldoras generalizada.
- No introducir navegación superior, pestañas o dashboard web como sustitución del shell aprobado.
- No ocultar estados críticos dentro de tooltips o menús.

## Revisión visual obligatoria

Cada PR que cambie UI debe incluir capturas de:

- 1280×800 a 100%;
- 1280×800 a 150%;
- 960×640 a 100%;
- estado Rest y al menos un estado Focus/Error/Active relevante.

La revisión compara, en este orden:

1. arquitectura y ubicación de regiones;
2. jerarquía y densidad;
3. tokens de color y tipografía;
4. estados y accesibilidad;
5. detalle decorativo.

No se aprueba una pantalla si “usa los colores correctos” pero cambia la composición o densidad aprobadas.

## Excepciones

Toda desviación requiere:

- captura comparativa;
- motivo técnico o de accesibilidad;
- componentes afectados;
- aprobación registrada en `07-decision-log.md`.
