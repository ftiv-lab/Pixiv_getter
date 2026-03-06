# Setup Guide

## Requirements

- Windows 10/11
- Python `3.13` recommended, `3.10+` supported
- Internet access for Pixiv API usage

## 1. Create a Virtual Environment

```powershell
cd O:\Tkinter\Pixiv_getter
python -m venv .venv
.\.venv\Scripts\activate
```

## 2. Install the Project

For normal local use:

```powershell
python -m pip install --upgrade pip
pip install -e ".[token]"
```

For development:

```powershell
pip install -e ".[dev,token]"
```

## 3. Create a Local Config File

The repository tracks a safe example file:

- `data/config.example.json`

Create your local runtime config from it:

```powershell
Copy-Item data\config.example.json data\config.json
```

If `data/config.json` is missing, the app can still read defaults from `data/config.example.json`.
Saving settings later will create or update `data/config.json`.

Then adjust values such as:

- `download_dir`
- `speed`
- `ui_language`
- `ui_theme`

## 4. Obtain a Pixiv Refresh Token

Possible flows:

- `gppt login-headless`
- `python get_token.py`

After obtaining the token, save it to Windows keyring:

```powershell
python -m pixiv_getter --setup
```

## 5. Run the CLI

Examples:

```powershell
python -m pixiv_getter --mode bookmarks
python -m pixiv_getter --mode following --speed slow
python -m pixiv_getter --mode user --id 12345
python -m pixiv_getter --mode bookmarks --dry-run
python -m pixiv_getter --mode bookmarks --dry-run --json-output --limit 5
```

## 6. Basic Validation

```powershell
pytest tests -v
dotnet test gui/PixivGetterGui.Tests -c Release
python tools/ci/check_i18n_keys.py --repo-root .
```

## Notes

- `data/config.json` is local-only and should not be committed
- `downloads/`, `dist/`, and `artifacts/` are runtime / output directories
