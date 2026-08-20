# Pulse Fluent Design System

Especificación visual y de interacción para la interfaz nativa de Set Snatcher en Windows 11.

## Estado

- Dirección visual: aprobada para especificación.
- Implementación: en curso en `src/SetSnatcher.App`.
- Tecnología objetivo: C# + WinUI 3.
- Aplicación heredada: Python + CustomTkinter; se conserva como fuente de requisitos funcionales y recuperación, no como referencia visual.

## Documentos

1. [Fundamentos](01-foundations.md)
2. [Componentes](02-components.md)
3. [Patrones y pantallas](03-patterns-and-screens.md)
4. [Accesibilidad y contenido](04-accessibility-and-content.md)
5. [Mapeo a WinUI 3](05-winui3-mapping.md)
6. [Plan de adopción](06-adoption-plan.md)
7. [Registro de decisiones](07-decision-log.md)
8. [Matriz de paridad funcional](08-functional-parity.md)
9. [Backlog de migración](09-product-backlog.md)
10. [Contrato de fidelidad visual](10-visual-conformance.md)

## Referencias visuales

- [Fundamentos del sistema](assets/pulse-fluent-foundations.png)
- [Componentes y patrones](assets/pulse-fluent-components.png)
- [Flujo principal de la cola](assets/pulse-fluent-main-flow.png)
- [Importación CSV e historial](assets/pulse-fluent-data-screens.png)
- [Configuración y estados del sistema](assets/pulse-fluent-settings-states.png)

Las pantallas aprobadas son referencias visuales canónicas. Deben leerse junto con el [contrato de fidelidad visual](10-visual-conformance.md), las reglas, medidas, estados y criterios de accesibilidad.

## Principios rectores

1. **Nativo:** debe sentirse en casa en Windows 11.
2. **Claro:** prioridad, estado y próxima acción deben ser evidentes.
3. **Operativo:** las tareas largas permanecen observables y controlables.
4. **Musical, no gamer:** identidad contemporánea y sobria, sin neón decorativo.

## Fuente de verdad

Cuando exista una discrepancia, prevalece este orden:

1. Requisitos funcionales y de seguridad.
2. Accesibilidad y comportamiento nativo de Windows.
3. Tokens y contratos de componentes de este sistema.
4. Mockups visuales.

Los mockups expresan intención. Las medidas, estados y reglas escritas constituyen el contrato de implementación.
