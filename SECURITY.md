# Security policy

## Supported versions

Only the latest release receives fixes.

## Reporting a vulnerability

Please report security problems **privately** through GitHub: open the repository's **Security** tab and choose **Report a vulnerability**. Do not open a public issue for a vulnerability.

Include:

* the version,
* what you did and what happened,
* and, if possible, a minimal folder layout that reproduces it.

Please do not send real personal files or log files containing your file names unless they are needed. You should get a first answer within 7 days.

## What counts as a security issue here

The tool promises never to delete, overwrite or move user files, and never to change OneDrive or Windows settings. Any of the following is treated as a security issue:

* a way to make it delete, overwrite, truncate or move a file it did not create;
* a way to make it write outside the chosen destination folder, for example through crafted names or links inside the OneDrive folder. Links that the user created inside the destination folder are followed like any other folder.
* a copy reported as verified whose content differs from the source;
* any change to registry, OneDrive or known-folder settings;
* any network access other than the cloud-file download that Windows performs when the user asked to download cloud-only files.

## Design notes

* Runs as the normal user (`asInvoker`). It never asks for administrator rights, installs nothing and adds nothing to Windows startup.
* Windows DLLs are loaded only from System32. The only program it starts is `%WINDIR%\explorer.exe`, when you click *Open log*.
* No network code of its own, no telemetry, no auto-update.
* Logs are written only to `%LOCALAPPDATA%\OneDriveFolderRestore\logs`. They contain file paths and SHA-256 values, not file contents. The OneDrive account e-mail is never read.
* Release binaries are built by GitHub Actions from the tagged source, and their SHA-256 is published next to them. They are not code-signed.
