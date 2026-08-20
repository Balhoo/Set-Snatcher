# Set Snatcher

[![CI](https://github.com/Balhoo/Set-Snatcher/actions/workflows/ci.yml/badge.svg)](https://github.com/Balhoo/Set-Snatcher/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/Balhoo/Set-Snatcher?display_name=tag)](https://github.com/Balhoo/Set-Snatcher/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-8B5CF6.svg)](LICENSE)
[![Windows 11](https://img.shields.io/badge/Windows-11-22D3EE.svg)](#requirements)

Set Snatcher is a native Windows 11 application for preparing DJ-oriented music sets. It turns SoundCloud links, playlists and Exportify CSV files into an ordered, observable download and conversion workflow powered by yt-dlp and FFmpeg.

The project showcases Windows desktop engineering, resilient process orchestration and a documented Fluent design system. Use it only with media you are authorized to download and in accordance with platform terms and copyright law.

![Pulse Fluent main flow](docs/design-system/assets/pulse-fluent-main-flow.png)

> **2.0 portfolio release:** the C# + WinUI 3 application is the active implementation. The earlier Python client is retained temporarily as a recovery reference while final parity and DJ filename rules are completed.

## Highlights

- Native **C# + WinUI 3** application following the Pulse Fluent design system.
- SoundCloud songs, public/private playlist links and shortened share links.
- Optional Netscape `cookies.txt` support stored outside the repository.
- Strictly sequential `identify → download → convert` pipeline: one track at a time.
- Adaptive pacing and automatic recovery for temporary HTTP 403/429 failures.
- Conservative DRM fallback matching through YouTube Music when a safe match exists.
- Exportify CSV validation and matching without receiving Spotify credentials.
- WAV, AIFF, FLAC, MP3 and AAC/M4A output.
- Persistent local preferences, fixed queue actions and sanitized session logs.
- 58 automated tests across domain and infrastructure layers.

## Architecture

```mermaid
flowchart LR
    UI["SetSnatcher.App\nWinUI 3 + Pulse Fluent"] --> Core["SetSnatcher.Core\nModels + contracts"]
    UI --> Infra["SetSnatcher.Infrastructure\nMedia + CSV + persistence"]
    Infra --> YT["yt-dlp"]
    Infra --> FF["FFmpeg"]
    Infra --> Local["Local settings and logs"]
```

| Project | Responsibility |
|---|---|
| `SetSnatcher.App` | Native Windows shell, queue, settings, help and user feedback |
| `SetSnatcher.Core` | Stable models, contracts and settings rules |
| `SetSnatcher.Infrastructure` | yt-dlp/FFmpeg orchestration, cookies, CSV matching and persistence |
| `SetSnatcher.*.Tests` | Domain and infrastructure regression tests |

The media pipeline uses one yt-dlp process per normal track to emit metadata and immediately continue downloading. SoundCloud and YouTube requests have independent adaptive gates, and only a confirmed DRM case opens the alternative-search path.

## Requirements

- Windows 11, x64.
- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) for source builds.
- Windows Developer Mode for the unsigned portfolio package.
- PowerShell 5.1 or newer.

yt-dlp, FFmpeg and Deno are downloaded locally and intentionally excluded from Git history.

## Run from source

```powershell
git clone https://github.com/Balhoo/Set-Snatcher.git
cd Set-Snatcher
powershell.exe -ExecutionPolicy Bypass -File .\scripts\setup-winui.ps1
powershell.exe -ExecutionPolicy Bypass -File .\scripts\run-winui.ps1
```

Application settings and sanitized logs are stored in:

```text
%LOCALAPPDATA%\SetSnatcher
```

## Portfolio release

Tagged builds are published on the [Releases page](https://github.com/Balhoo/Set-Snatcher/releases). Extract the complete archive and run:

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\install-release.ps1
```

The current artifact is an unsigned portfolio build and therefore requires Developer Mode. A signed MSIX installer is planned for a later distribution milestone.

## Test and build

```powershell
dotnet restore .\SetSnatcher.slnx
dotnet test .\SetSnatcher.slnx --configuration Release
dotnet build .\src\SetSnatcher.App\SetSnatcher.App.csproj --configuration Release -p:Platform=x64
```

GitHub Actions runs the same checks on every push and pull request to `main`.

## Design system

Pulse Fluent is documented as an implementation-ready UI kit rather than a loose mood board:

- [Foundations](docs/design-system/01-foundations.md)
- [Components](docs/design-system/02-components.md)
- [Patterns and screens](docs/design-system/03-patterns-and-screens.md)
- [WinUI 3 mapping](docs/design-system/05-winui3-mapping.md)
- [Visual conformance](docs/design-system/10-visual-conformance.md)
- [Native migration status](docs/migration-status.md)

![Pulse Fluent components](docs/design-system/assets/pulse-fluent-components.png)

## Security and privacy

- Cookies, personal configuration, logs, CSV exports and downloaded media are ignored by Git.
- Cookie content is never written to diagnostics or session logs.
- Executable dependencies are downloaded during setup/release assembly, not committed.
- Set Snatcher does not bypass geographic restrictions or platform protections.

See [SECURITY.md](SECURITY.md) for repository hygiene guidance.

## Roadmap

- Signed MSIX distribution.
- Approved DJ filename-rule contract and test corpus.
- Advanced history and resumable sessions.
- Removal of the Python recovery implementation after native parity sign-off.

## License

MIT © 2026 Alan Berra.
