# Security

## Supported version

Security fixes target the current `2.x` native Windows implementation. The
legacy Python client is retained for migration recovery and does not receive
new features.

Set Snatcher can optionally read a cookies file selected by the user. Cookies,
download logs, exported CSV files, local configuration and downloaded media
must never be committed to the repository.

The included `.gitignore` excludes these files. Before every public release,
review the staged Git files with `git status` and confirm that no credentials,
cookies, personal paths or downloaded media are present.

If a sensitive file is committed, revoke or rotate the affected session first,
then remove the file from the complete Git history before publishing again.

## Reporting a vulnerability

Please use the repository's private GitHub Security Advisory form instead of a
public issue when a report contains exploit details or sensitive information.
Include the affected version, reproduction steps and expected impact. Do not
include browser cookies, downloaded media or personal paths.
