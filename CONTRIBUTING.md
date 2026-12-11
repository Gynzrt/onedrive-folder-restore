# Contributing

Thanks for helping. This tool handles people's personal files, so safety comes before features.

## Ground rules

* The tool must never delete, overwrite or move a user's file, and must never change OneDrive or Windows settings. A change that weakens this will not be merged.
* Every behaviour change needs a test. File-system logic is tested against the in-memory `FakeFileSystem`. Anything that depends on real NTFS or Cloud Files behaviour also gets an integration test.
* Keep user-facing text in `Core/Text/Strings.cs`, in both English and Vietnamese. A test fails if a translation is missing.

## Getting started

1. Install the .NET 10 SDK on Windows.
2. Build and test with `dotnet test`. It must pass with zero warnings, because warnings are treated as errors.
3. For a portable build, run `pwsh build/publish.ps1`.

## Reporting results from real OneDrive accounts

Reports from real setups are very valuable, because automated tests cannot sign in to OneDrive. See the README section *Not covered by automated tests*. Please remove personal names and paths before posting logs.
