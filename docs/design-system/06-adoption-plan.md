# 06 · Plan de adopción

## Alcance recomendado del MVP WinUI 3

Incluye:

- Cola vacía, análisis y cola preparada.
- Descarga, conversión, pausa, cancelación y resultado por pista.
- Importación CSV con validación previa.
- Configuración de herramientas, salida, formato, reglas DJ y metadatos.
- Errores recuperables, logs saneados y apertura de carpeta.

Posterior al MVP:

- Historial avanzado y duplicación de sesiones.
- Notificaciones en segundo plano.
- Tema claro.
- Drag and drop avanzado y reordenamiento múltiple.

## Fases

### 0. Decisiones y trazabilidad

- Aprobar esta documentación.
- Inventariar comportamiento actual y casos límite.
- Crear backlog con criterios de aceptación.
- Decidir estrategia: migración incremental o reescritura paralela.

### 1. Base del sistema

- Crear solución WinUI 3.
- Añadir ResourceDictionaries y galería interna de componentes.
- Implementar tokens, tema oscuro, tipografía y foco.
- Automatizar comprobaciones de formato y pruebas.

Salida: todos los componentes base visibles y verificables sin lógica real.

### 2. Dominio y servicios

- Extraer contratos de cola, herramientas, configuración y procesos.
- Modelar progreso y cancelación.
- Implementar almacenamiento local seguro.
- Probar reglas de nombres y comandos sin UI.

### 3. Flujo principal

- Cola vacía y análisis.
- Edición de cola.
- Ejecución y observabilidad por pista.
- Resultado y recuperación de errores.

### 4. Flujos secundarios

- Importación CSV.
- Configuración.
- Historial si entra al alcance aprobado.
- Ayuda y diagnósticos.

### 5. Validación y entrega

- Teclado, Narrator, alto contraste y escalado.
- Ventanas mínima y objetivo.
- Pruebas con rutas largas, Unicode, errores de red y herramientas ausentes.
- Empaquetado y actualización de documentación.

## Definition of Done para un componente

- Usa tokens; no contiene colores o medidas arbitrarias.
- Implementa estados visuales y de entrada.
- Es usable con teclado y Narrator.
- Funciona a 100–200% de escala.
- Incluye ejemplo en la galería interna.
- Tiene prueba del comportamiento relevante.
- Está documentado si introduce una excepción al sistema.

## Preparación para GitHub

Cuando se conecte el repositorio:

- Crear issues por fase, no por pantalla aislada.
- Añadir etiquetas: `design-system`, `winui3`, `accessibility`, `migration`, `decision`.
- Usar ADRs para tecnología, persistencia, empaquetado y estrategia de procesos.
- Incluir capturas y criterios de aceptación en PRs visuales.
- Proteger secretos, cookies, logs, binarios y descargas mediante `.gitignore` y revisión previa.
- Ejecutar CI para build, pruebas y análisis antes de fusionar.

## Riesgos

| Riesgo | Mitigación |
|---|---|
| Reescritura funcional y visual simultánea | Separar contratos y pruebas antes de sustituir la UI |
| Progreso difícil de obtener de procesos externos | Definir parser y modelo de eventos desde el inicio |
| Diferencias entre mockup y controles nativos | Priorizar comportamiento WinUI y documentar excepciones |
| Exposición de cookies o rutas | Sanitización, almacenamiento local y diagnósticos seguros |
| Alcance excesivo del historial | Mantenerlo fuera del MVP si no existe persistencia estable |
