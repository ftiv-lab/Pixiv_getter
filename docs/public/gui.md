# GUI Guide

## Overview

`Pixiv_getter` includes a C# WPF GUI that works with the Python backend.

Current GUI features include:

- Japanese / English switching
- settings management
- light / dark theme selection
- history viewer
- help pages
- drag and drop for Pixiv URLs
- diagnostics logging

Run these commands from the repository root unless noted otherwise.

## Build the GUI from Source

```powershell
dotnet build gui/PixivGetterGui -c Release
dotnet run --project gui/PixivGetterGui -c Release
```

## Useful Local Smoke Check

```powershell
dotnet run --project gui/PixivGetterGui -c Release -- --autorun-bookmarks-dry-run
```

## Build a Packaged Windows Artifact

```powershell
.\gui\publish.bat
```

Output:

- `dist\PixivGetterGui\PixivGetterGui.exe`

## Current Packaging Limitation

The packaged GUI is validated by smoke tests, but it does not yet bundle a Python runtime.

At the moment, the GUI expects one of these:

- a future bundled runtime
- a configured Python path
- or a repository-local `.venv`

For configuration defaults, the GUI can read:

- `data/config.json`
- or fall back to `data/config.example.json`

## Contributor / Release Validation

Full smoke:

```powershell
powershell -ExecutionPolicy Bypass -File tools\release\run_packaged_smoke.ps1
```

Smoke without re-running publish:

```powershell
powershell -ExecutionPolicy Bypass -File tools\release\run_packaged_smoke.ps1 -SkipPublish
```

Smoke coverage:

- packaged EXE exists
- help resources exist
- launch succeeds
- diagnostics logs are written
- local repo config is not modified
- degraded behavior is descriptive when Python is unavailable

## Diagnostics Logs

- Primary: `gui/PixivGetterGui/bin/*/net8.0-windows/logs/`
- Fallback: `%LocalAppData%/PixivGetterGui/logs/`

## Status

- Development preview
- Good for local use and technical validation
- Not yet a polished one-click end-user installer
