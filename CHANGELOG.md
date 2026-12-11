# Changelog

All notable changes are listed here. Versions follow [Semantic Versioning](https://semver.org/).

## [0.1.0] – 2026-12-11

First public release.

### Added
- Read-only scan of Desktop, Documents, Pictures, Music and Videos folders that are inside, or left in, a personal OneDrive.
- Dry-run preview of every file.
- Verified copy: SHA-256 while reading and again after writing, source-change check, no overwrite, timestamps and attributes kept.
- Name clashes: keep both (`name (OneDrive).ext`) or skip. Identical files are recognised, so re-runs do not duplicate.
- Optional download of cloud-only files through the Windows Cloud Files API.
- JSON Lines log of every run.
- Window app (WinForms) and command line (`ofr`), in English and Vietnamese.
- Detection of work/school accounts and OneDrive admin policies, which are reported as not supported.
- Portable self-contained build for Windows 10/11 x64.

[0.1.0]: https://github.com/Gynzrt/onedrive-folder-restore/releases/tag/v0.1.0
