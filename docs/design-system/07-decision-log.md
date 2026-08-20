# 07 · Registro de decisiones

## Decisiones aprobadas

| ID | Decisión | Estado |
|---|---|---|
| PF-001 | El sistema se denomina Pulse Fluent Design System | Aprobada |
| PF-002 | La plataforma objetivo es Windows 11 con C# + WinUI 3 | Aprobada |
| PF-003 | Tema inicial oscuro, carbón/azul muy oscuro | Aprobada |
| PF-004 | Violeta para acción, selección y foco | Aprobada |
| PF-005 | Cian para progreso y datos activos | Aprobada |
| PF-006 | Verde solo para éxito | Aprobada |
| PF-007 | Estética profesional y musical, no gamer | Aprobada |
| PF-008 | Fluent/WinUI nativo antes que fidelidad literal al mockup | Aprobada |
| PF-009 | NavigationView como arquitectura raíz | Aprobada |
| PF-010 | MVVM y servicios desacoplados como arquitectura objetivo | Aprobada |
| PF-011 | Reescritura paralela con paridad funcional antes del reemplazo | Aprobada |
| PF-012 | Windows 11 como mínimo de producto; Windows App SDK estable fijado por versión | Aprobada |
| PF-013 | MSIX como distribución principal; unpackaged solo para desarrollo/contingencia | Aprobada |
| PF-014 | Historial avanzado fuera del MVP | Aprobada |
| PF-015 | Persistencia local JSON versionada, sin base de datos en el MVP | Aprobada |
| PF-016 | Binarios administrados por instalación y actualización explícita, nunca silenciosa | Aprobada |
| PF-017 | Descargas estrictamente secuenciales: una canción a la vez, con pausa cooperativa | Aprobada |
| PF-018 | Tema oscuro en el MVP; tema claro posterior | Aprobada |
| PF-019 | Español inicial con toda cadena preparada para localización mediante recursos | Aprobada |
| PF-020 | Sin telemetría por defecto; diagnósticos locales y exportación voluntaria | Aprobada |
| PF-021 | Las láminas VR-01–03 son la referencia visual canónica de implementación | Aprobada |
| PF-022 | Toda desviación visual requiere comparación, justificación y aprobación | Aprobada |
| PF-023 | Las reglas DJ quedan diferidas hasta definir y aprobar su contrato funcional | Aprobada |

## Consecuencias de las decisiones técnicas

### PF-011 · Estrategia de migración

La aplicación WinUI 3 se desarrolla junto a la versión Python estable. La versión existente permanece disponible hasta que una matriz de paridad confirme los flujos críticos. No se intenta introducir WinUI 3 dentro de CustomTkinter ni sustituir módulos en producción de manera gradual.

### PF-012 · Plataforma

- Mínimo de producto: Windows 11, compilación 22000 o posterior.
- Desarrollo: versión estable vigente de Windows App SDK, fijada exactamente en el repositorio y actualizada mediante PR dedicado.
- No usar canales Preview o Experimental en entregas.
- La versión de Windows App SDK no se codifica permanentemente en este documento porque tiene ciclo propio; la solución y el lock de dependencias serán la fuente de verdad.

### PF-013 · Distribución

MSIX ofrece instalación limpia, identidad de paquete y una ruta clara para actualizaciones e integración con Windows. Se conservará un perfil unpackaged para iteración local o contingencia, pero no será el artefacto principal de usuario.

### PF-014 · Historial

El MVP puede mostrar el resultado de la sesión actual y conservar logs. La búsqueda, filtrado, duplicación y navegación histórica se implementan después de estabilizar persistencia y flujo principal.

### PF-015 · Persistencia

- `settings.v1.json`: preferencias del usuario.
- `session.v1.json`: snapshot recuperable de la sesión actual.
- `logs/`: diagnóstico textual saneado.
- Escritura atómica mediante archivo temporal y reemplazo.
- Campo obligatorio `schemaVersion` y migradores explícitos.

SQLite se reconsiderará solo si historial, búsqueda o volumen de datos justifican la complejidad.

### PF-016 · yt-dlp y FFmpeg

- La app detecta versión, integridad y disponibilidad.
- La instalación puede incluir versiones conocidas o descargarlas desde fuentes oficiales durante setup.
- Toda actualización requiere acción o consentimiento explícito, muestra versión/origen y permite reintento.
- No se descargan ejecutables durante una tarea musical sin avisar.
- Hashes y procedencia se registran en el proceso de release, no en telemetría.

### PF-017 · Secuencia y pausa

- Solo existe un trabajo de descarga y conversión activo; no es configurable.
- Identificación, alternativas y descarga comparten coordinadores por servicio para evitar ráfagas de solicitudes.
- `Pausar` impide iniciar nuevas pistas y solicita pausa/cancelación controlada solo cuando el proceso subyacente lo soporte.
- Una conversión ya iniciada puede terminar antes de entrar en pausa.
- La UI debe decir `Pausando…` hasta alcanzar un límite seguro.

### PF-018 y PF-019 · Tema e idioma

El MVP entrega tema oscuro. Todos los colores permanecen semánticos para permitir tema claro posterior. El español es el idioma inicial, pero ninguna cadena visible se escribe directamente en XAML o code-behind; se resuelve desde recursos localizables.

### PF-020 · Privacidad

No se recopilan eventos, identificadores ni fallos automáticamente. El usuario puede copiar o exportar un paquete de diagnóstico saneado. Cualquier telemetría futura requerirá una nueva decisión, consentimiento explícito y documentación de datos y retención.

### PF-021 · Icono de aplicación Captured Pulse

- Fecha: 2026-08-13.
- La marca combina una onda de audio violeta, una flecha de captura y un arco cian sobre una placa carbón.
- El exterior de la placa es transparente; el verde utilizado durante la extracción es únicamente un croma técnico y nunca forma parte de la identidad ni de los assets distribuidos.
- El archivo maestro aprobado es `assets/set-snatcher-icon-captured-pulse-v1.png`.
- De este maestro se derivan las escalas de Windows, Store, Inicio, splash y el `.ico` multirresolución, conservando la misma composición.
- No se añaden letras, iniciales ni marcas de terceros.

## Decisiones pendientes para la fase de implementación

1. Nombre y estructura exacta de la solución C#.
2. Patrón MVVM y librería auxiliar, si alguna.
3. Canal de distribución inicial: GitHub Releases, Store o ambos.
4. Certificado y firma de MSIX.
5. Versión estable exacta de Windows App SDK al crear la solución.
6. Formato final del manifiesto de herramientas y hashes.
7. Contrato de reglas DJ: transformaciones, precedencia, ejemplos y compatibilidad hacia atrás.

## Exclusión temporal · Reglas DJ

Durante el MVP inicial de migración:

- la lógica Python existente no se elimina ni se modifica;
- la versión C# no ofrece un interruptor que sugiera reglas DJ funcionales;
- no se aplican transformaciones de nombres no aprobadas;
- los nombres de salida siguen la metadata resuelta y una sanitización mínima de Windows;
- la paridad `FP-006` queda bloqueada explícitamente, no fallida;
- retirar Python continúa prohibido hasta resolver y validar este punto.

## Cómo registrar cambios

Cada cambio que altere tokens, comportamiento transversal o arquitectura debe incluir:

- problema;
- decisión;
- alternativas consideradas;
- consecuencias;
- fecha y responsable;
- componentes o pantallas afectados.

Las decisiones no se borran: se marcan como reemplazadas y enlazan a la nueva decisión.
