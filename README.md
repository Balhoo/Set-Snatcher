# Set Snatcher

Set Snatcher is a Windows desktop utility for preparing DJ-oriented music sets.
It resolves tracks with `yt-dlp`, converts audio with FFmpeg, applies optional
filename rules and metadata, and exports workflow information to CSV.

> Portfolio project. Use it only with media you are authorized to download and
> in accordance with the applicable platform terms and copyright laws.

## Highlights

- Desktop interface built with Python and CustomTkinter.
- WAV, AIFF, FLAC, MP3 and AAC/M4A output options.
- YouTube Music search and playlist/set workflows.
- Optional DJ-oriented filename cleanup and metadata embedding.
- Session logs and configuration stored outside the repository.
- External tooling kept out of Git history and installed by a setup script.

## Project structure

```text
Set-Snatcher/
├── assets/                 # Local yt-dlp and FFmpeg binaries (ignored by Git)
├── scripts/
│   ├── setup.ps1           # Installs Python dependencies and local tools
│   └── run.ps1             # Launches the application
├── src/set_snatcher/       # Application source
├── tests/                  # Unit tests for reusable helpers
├── config.example.json     # Safe configuration reference
├── pyproject.toml
└── requirements.txt
```

Historical prototypes and local exports may exist in `archive/` and
`local-data/`, but both directories are intentionally excluded from Git.

## Requirements

- Windows 10 or newer, 64-bit.
- Python 3.11 or newer.
- PowerShell 5.1 or newer.

## Setup

From PowerShell in the project directory:

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\scripts\setup.ps1
```

The script installs the Python package locally and downloads:

- `yt-dlp.exe` from the official yt-dlp GitHub release.
- FFmpeg Essentials from the Windows builds linked by the FFmpeg project.

The downloaded executables remain local and are not committed.

## Run

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\scripts\run.ps1
```

Configuration and logs are stored under:

```text
%LOCALAPPDATA%\SetSnatcher
```

## Tests

```powershell
python -m unittest discover -s tests -v
```

## Privacy and repository hygiene

Never commit browser cookies, personal configuration, logs, downloaded media or
CSV exports. Review `SECURITY.md` and run `git status` before every push.

## License

MIT © 2026 Alan Berra.
