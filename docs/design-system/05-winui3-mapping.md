# 05 · Mapeo a WinUI 3

Este documento define intención técnica; los nombres finales de recursos se validarán al crear la solución C#.

## Controles

| Patrón Pulse Fluent | Control WinUI 3 recomendado | Nota |
|---|---|---|
| Navegación raíz | `NavigationView` | PaneDisplayMode adaptable |
| Barra de comandos | `CommandBar` / title bar personalizada | Mantener región de arrastre |
| Cola | `ListView` con `DataTemplate` | Virtualización y selección |
| Tabla CSV/historial | `ListView` o `ItemsRepeater` | DataGrid solo si se adopta dependencia aprobada |
| Botones | `Button`, `DropDownButton`, `SplitButton` | Estilos semánticos |
| Entrada | `TextBox`, `SearchBox`, `NumberBox` | Validación externa al placeholder |
| Selección | `CheckBox`, `RadioButton`, `ToggleSwitch`, `ComboBox` | Comportamiento nativo |
| Progreso | `ProgressBar`, `ProgressRing` | Cian mediante recursos temáticos |
| Mensajes | `InfoBar` | Severidad nativa |
| Detalle plegable | `Expander` | Detalles técnicos y opciones avanzadas |
| Menús | `MenuFlyout`, `CommandBarFlyout` | Acciones contextuales |
| Confirmación | `ContentDialog` | Una decisión bloqueante |
| Notificación | `AppNotification` | Resultado en segundo plano |
| Carpetas/archivos | Pickers de Windows App SDK | Inicialización con HWND cuando aplique |

## Recursos propuestos

Separación sugerida:

```text
Styles/
├── PulseColors.xaml
├── PulseBrushes.xaml
├── PulseTypography.xaml
├── PulseMetrics.xaml
├── PulseButtons.xaml
├── PulseInputs.xaml
├── PulseNavigation.xaml
├── PulseQueue.xaml
└── PulseTheme.xaml
```

Convención:

- Colores: `PulseColorCanvas`, `PulseColorActionPrimary`.
- Brushes: `PulseBrushCanvas`, `PulseBrushStatusSuccess`.
- Medidas: `PulseSpacing16`, `PulseRadiusControl`, `PulseControlHeightDefault`.
- Estilos: `PulsePrimaryButtonStyle`, `PulseTrackListViewItemStyle`.

## Temas

- Primera entrega: tema oscuro.
- Los tokens deben usar `ThemeResource` cuando el valor pueda variar por tema o alto contraste.
- No bloquear los colores del sistema para selección, foco o accesibilidad sin una razón comprobada.
- Un tema claro futuro deberá redefinir tokens, no duplicar vistas.

## Arquitectura de presentación

- MVVM como separación objetivo entre vista, estado y operaciones.
- Modelos de pantalla inmutables o con notificación explícita.
- Servicios de yt-dlp/FFmpeg no conocen controles de UI.
- Progreso se representa con fase, porcentaje opcional, bytes, velocidad, ETA y resultado.
- Cancelación usa `CancellationToken`; pausa requiere contrato explícito del servicio.
- La cola conserva estado por pista y resumen de sesión.

## Modelo de estado sugerido

```text
TrackState = Queued | Resolving | Downloading | Converting | Completed | Warning | Failed | Cancelled
SessionState = Empty | Analyzing | Ready | Running | Paused | Completed | Failed | Cancelled
```

Cada estado define:

- Etiqueta localizada.
- Icono Fluent.
- token de color semántico.
- acciones permitidas.
- datos operativos disponibles.

## Diferencias con la aplicación actual

La implementación existente en Python/CustomTkinter mantiene la lógica funcional en una sola unidad grande. La migración debería extraer antes o durante el cambio:

- resolución/búsqueda;
- cola y orquestación;
- proceso yt-dlp/FFmpeg;
- reglas de nombres y metadatos;
- configuración y almacenamiento local;
- historial y diagnósticos.

La nueva UI no debe invocar procesos directamente desde code-behind salvo adaptadores mínimos.
