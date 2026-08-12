# Security

Set Snatcher can optionally read a cookies file selected by the user. Cookies,
download logs, exported CSV files, local configuration and downloaded media
must never be committed to the repository.

The included `.gitignore` excludes these files. Before every public release,
review the staged Git files with `git status` and confirm that no credentials,
cookies, personal paths or downloaded media are present.

If a sensitive file is committed, revoke or rotate the affected session first,
then remove the file from the complete Git history before publishing again.
