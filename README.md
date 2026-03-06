# Pixiv Getter

Personal Pixiv archive downloader for Windows.

This project currently contains:

- a Python CLI backend
- a C# WPF GUI frontend
- local diagnostics tooling
- packaged smoke checks for Windows builds

## Status

- Development preview
- Source-first project for local use and technical validation
- Not yet a polished one-click end-user release
- Current packaged GUI build does **not** bundle a Python runtime

## What It Can Do

- Download from `bookmarks`
- Download from `following`
- Download from a specific Pixiv user ID
- Run in `--dry-run` mode before executing downloads
- Stream JSON Lines progress for GUI integration with `--json-output`
- Use a Windows GUI with:
  - Japanese / English UI switching
  - settings and theme switching
  - history viewer
  - built-in help
  - URL drag and drop
  - diagnostics logging

## What It Does Not Do Yet

- No one-click installer yet
- No bundled Python runtime yet
- No public GitHub release artifacts yet

## Requirements

- Windows 10/11
- Python `3.13` recommended, `3.10+` supported
- .NET 8 SDK for building the GUI from source

## Quick Start

1. Clone the repository and enter the project directory
   - `git clone https://github.com/ftiv-lab/Pixiv_getter.git`
   - `cd Pixiv_getter`
2. Create and activate a virtual environment
   - `python -m venv .venv`
   - `.\.venv\Scripts\activate`
3. Install the project
   - `python -m pip install --upgrade pip`
   - `pip install -e ".[token]"`
4. Create a local config from the public example
   - `Copy-Item data\config.example.json data\config.json`
   - If `download_dir` is left blank, the default local `downloads\` folder is used
5. Obtain and save your Pixiv refresh token
   - Obtain a refresh token using your preferred flow
   - Example options:
      - `gppt login-headless`
      - `python get_token.py`
   - Save it with:
      - `python -m pixiv_getter --setup`
6. Run a mode
   - Bookmarks: `python -m pixiv_getter --mode bookmarks`
   - Following: `python -m pixiv_getter --mode following --speed slow`
   - Specific user: `python -m pixiv_getter --mode user --id 12345`
   - Dry run: `python -m pixiv_getter --mode bookmarks --dry-run`
   - JSON Lines: `python -m pixiv_getter --mode bookmarks --dry-run --json-output --limit 5`

## Configuration

- Public example config:
  - `data/config.example.json`
- Local runtime config:
  - `data/config.json`
- Current behavior:
  - if `data/config.json` is missing, the app falls back to `data/config.example.json` for read-only defaults
  - saving settings writes `data/config.json`
- Recommended first step:
  - copy `data/config.example.json` to `data/config.json`
  - then adjust values like `download_dir`, `ui_language`, and `ui_theme`

## Public Docs

- Docs index: `docs/public/index.md`
- Setup guide: `docs/public/setup.md`
- GUI guide: `docs/public/gui.md`

## GUI

Build from source:

- `dotnet build gui/PixivGetterGui -c Release`
- `dotnet run --project gui/PixivGetterGui -c Release`

Useful local check:

- `dotnet run --project gui/PixivGetterGui -c Release -- --autorun-bookmarks-dry-run`

## Packaged Windows Build

Build a self-contained WPF artifact:

- `.\gui\publish.bat`

Output:

- `dist\PixivGetterGui\PixivGetterGui.exe`

Current limitation:

- The packaged GUI is smoke-tested, but Python is still expected to be available separately through:
  - a bundled runtime in the future
  - a configured Python path
  - or a repository-local `.venv`

## Troubleshooting

- Crash logs:
  - `gui/PixivGetterGui/bin/*/net8.0-windows/logs/`
  - `%LocalAppData%/PixivGetterGui/logs/`

## For Contributors

- Development extras: `pip install -e ".[dev,token]"`
- Python tests: `pytest tests -v`
- .NET tests: `dotnet test gui/PixivGetterGui.Tests -c Release`
- i18n integrity: `python tools/ci/check_i18n_keys.py --repo-root .`

### Packaged Smoke

Full packaged smoke:

- `powershell -ExecutionPolicy Bypass -File tools\release\run_packaged_smoke.ps1`

Re-run smoke without publish:

- `powershell -ExecutionPolicy Bypass -File tools\release\run_packaged_smoke.ps1 -SkipPublish`

What it verifies:

- publish output exists
- help resources are present
- packaged EXE launches
- diagnostics logs are written
- repository `data/config.json` is not modified
- degraded behavior is descriptive when no Python runtime is available

Artifacts:

- `artifacts/smoke/packaged/summary.txt`
- `artifacts/smoke/packaged/detail.log`

### Quality Gates (Local)

- .NET coverage:
  - `dotnet test gui/PixivGetterGui.Tests -c Release --collect:"XPlat Code Coverage" --results-directory artifacts/testresults`
- Python coverage:
  - `pytest tests -q --cov=src/pixiv_getter --cov-report=xml:artifacts/coverage/python-coverage.xml --cov-fail-under=85`
- Coverage gate:
  - `python tools/ci/enforce_coverage_gate.py --dotnet artifacts/coverage/dotnet-coverage.xml --python artifacts/coverage/python-coverage.xml --dotnet-threshold 75 --python-threshold 85`

### CI Lanes

- `PR Fast Lane`: build + tests + i18n key integrity checks + packaged publish/smoke
- `Quality Nightly`: coverage reports + threshold gate + pip-audit
- `Quality Weekly Mutation`: flaky detection + Stryker.NET mutation run

### Repository Layout

- `src/pixiv_getter/`: Python backend
- `gui/PixivGetterGui/`: WPF GUI
- `gui/PixivGetterGui.Tests/`: GUI tests
- `tests/`: Python tests
- `tools/release/`: release and smoke scripts
- `docs/public/`: public-facing documentation

## Responsible Use

- Personal use only
- Respect Pixiv terms of service
- Respect creators' rights and redistribution restrictions

## License

- MIT
- See `LICENSE`
