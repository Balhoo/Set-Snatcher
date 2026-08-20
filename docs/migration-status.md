# Estado de migración a C# + WinUI 3

## Estado actual

La aplicación WinUI 3 se desarrolla en paralelo a la versión Python estable. La interfaz aplica el sistema **Pulse Fluent** aprobado y ya dispone de un motor C# para análisis, importación CSV, configuración, descarga y conversión.

La versión Python **no se elimina todavía**. Sigue siendo la referencia de recuperación hasta validar la paridad y resolver el contrato pendiente de reglas DJ.

## Solución

- `src/SetSnatcher.App`: interfaz nativa WinUI 3 empaquetada.
- `src/SetSnatcher.Core`: modelos y contratos independientes de la UI.
- `src/SetSnatcher.Infrastructure`: yt-dlp, FFmpeg, CSV y persistencia local.
- El flujo Exportify abre la aplicación web en el navegador predeterminado y recibe el CSV mediante selector o arrastrar y soltar. Las credenciales de Spotify nunca pasan por Set Snatcher y la importación no inicia descargas automáticamente.
- Los enlaces y playlists de SoundCloud se resuelven como entradas completas, conservan sus URLs de SoundCloud y reciben las cookies configuradas durante análisis y descarga. Solo las filas Exportify sin URL descargable se buscan en YouTube Music.
- La cola utiliza controles de sesión funcionales para formato y metadatos; iniciar, pausar y cancelar permanecen fijos en la barra inferior.
- Las preferencias se guardan automáticamente en el perfil local: formato, carpeta base, creación de carpetas por sesión, normalización, conservación del original, metadatos, portada y cookies. La carpeta base también puede elegirse con el selector nativo de Windows. Las descargas son siempre secuenciales y esa regla no es configurable.
- Las playlists comienzan con un sondeo rápido que muestra nombre, origen y cantidad antes de iniciar el procesamiento progresivo.
- El flujo de playlists es progresivo y estrictamente secuencial: después del sondeo rápido, un único proceso de yt-dlp identifica una canción y comienza su descarga; Set Snatcher la convierte por completo y solo entonces avanza a la siguiente. La excepción es DRM, que requiere detener SoundCloud y resolver una alternativa antes de descargar. La pantalla de preparación permanece disponible para agregar más playlists y la barra fija conserva pausa y cancelación.
- La bandeja de entrada admite varias playlists pendientes, selección individual o múltiple y una acción para agregar todas a la cola; cada playlist preparada se muestra en un grupo desplegable.
- La identificación de SoundCloud distingue pistas protegidas con DRM, restricciones regionales y límites temporales 429. Las fallas temporales permanecen visibles y pueden reintentarse desde su playlist; solo las pistas resueltas entran a la cola de descarga.
- Cuando el yt-dlp actual confirma DRM, Set Snatcher conserva los metadatos de SoundCloud y busca una alternativa en YouTube Music. La sustitución automática exige coincidencia suficiente de artista, título y duración; si no es segura, la pista queda visible para revisión.
- El fallback DRM también se activa si una URL pública de SoundCloud revela la protección únicamente al comenzar la descarga.
- La búsqueda de alternativas DRM usa resultados planos de metadatos, evita el intento vacío con `site:music.youtube.com` y evalúa hasta tres coincidencias; las solicitudes de red permanecen serializadas y la selección conserva el control de confianza por artista, título y duración.
- Set Snatcher incluye Deno como runtime JavaScript local para yt-dlp/EJS, requerido por el soporte moderno de YouTube y necesario para evitar descargas parciales o errores HTTP 403 en algunas alternativas.
- Las descargas de alternativas de YouTube fuerzan IPv4 y, ante un 403 temporal de Google Video, vuelven a extraer una URL firmada nueva. Los reintentos cambian de forma controlada entre el cliente predeterminado, `web_embedded` y `android_vr`, sin reutilizar archivos parciales.
- Las rutas y versiones de yt-dlp, FFmpeg y Deno se conservan en memoria durante la sesión; solo `Comprobar` y `Buscar actualizaciones` invalidan ese caché. Así se evitan tres procesos auxiliares por cada canción.
- Si el usuario de SoundCloud representa a un sello y no al artista, el fallback recupera los metadatos completos de la pista y pondera principalmente título y duración. Si no existe una alternativa segura, la fila queda como aviso para revisión, no como fallo técnico.
- La portada se incrusta solo en formatos compatibles (MP3, FLAC y M4A); WAV y AIFF conservan metadatos sin solicitar un postproceso de miniatura incompatible.
- La resolución de referencias internas de SoundCloud usa una sola secuencia con pausas y retroceso progresivo para respetar el límite aproximado de la API, en lugar de paralelizar solicitudes y provocar bloqueos prematuros.
- `tests/SetSnatcher.Core.Tests`: pruebas del dominio.
- `tests/SetSnatcher.Infrastructure.Tests`: pruebas de infraestructura sin descargas reales.

## Compilar y ejecutar

Requisitos locales:

- Windows 11 con Developer Mode habilitado.
- .NET SDK 10.0.400; el repositorio lo fija mediante `global.json`.
- yt-dlp y FFmpeg en `assets`, en `PATH` o en una ruta detectada por la aplicación.

Desde PowerShell:

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\scripts\run-winui.ps1
```

El script compila, registra el layout MSIX de depuración y abre Set Snatcher mediante su identidad de paquete. Esto evita depender del fallback de `dotnet run` del paquete WinApp, que requiere un host `dotnet` instalado globalmente.

## Verificación automatizada

```powershell
C:\Development\Projects\.dotnet\dotnet.exe test .\tests\SetSnatcher.Core.Tests\SetSnatcher.Core.Tests.csproj
C:\Development\Projects\.dotnet\dotnet.exe test .\tests\SetSnatcher.Infrastructure.Tests\SetSnatcher.Infrastructure.Tests.csproj
C:\Development\Projects\.dotnet\dotnet.exe build .\src\SetSnatcher.App\SetSnatcher.App.csproj -c Debug -p:Platform=x64
```

## Exclusiones aprobadas

- Reglas DJ: diferidas hasta aprobar transformaciones, precedencia y corpus de ejemplos.
- Historial avanzado: posterior al MVP; los logs locales de sesión no implican todavía una pantalla de historial completa.
- Retiro de Python: prohibido hasta completar paridad, sesiones reales y una entrega estable recuperable.

## Datos locales

La configuración y los logs de la versión WinUI se guardan en `%LOCALAPPDATA%\SetSnatcher`. No se almacenan cookies dentro de los logs ni se incorporan descargas al repositorio.
