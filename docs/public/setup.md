# Setup Guide

## Requirements

- Windows 10/11
- Python `3.13` recommended, `3.10+` supported
- Internet access for Pixiv API usage

## 1. Clone the Repository

```powershell
git clone https://github.com/ftiv-lab/Pixiv_getter.git
cd Pixiv_getter
```

## 2. Create a Virtual Environment

```powershell
python -m venv .venv
.\.venv\Scripts\activate
```

## 3. Install the Project

For normal local use:

```powershell
python -m pip install --upgrade pip
pip install -e ".[token]"
```

For development:

```powershell
pip install -e ".[dev,token]"
```

## 4. Create a Local Config File

The repository tracks a safe example file:

- `data/config.example.json`

Create your local runtime config from it:

```powershell
Copy-Item data\config.example.json data\config.json
```

If `data/config.json` is missing, the app can still read defaults from `data/config.example.json`.
Saving settings later will create or update `data/config.json`.
If `download_dir` is left blank, the app uses the local `downloads\` folder.

Then adjust values such as:

- `download_dir`
- `speed`
- `ui_language`
- `ui_theme`

## 5. Obtain a Pixiv Refresh Token

Possible flows:

- `gppt login-headless`
- `python get_token.py`

After obtaining the token, save it to Windows keyring:

```powershell
python -m pixiv_getter --setup
```

## 6. Run the CLI

Examples:

```powershell
python -m pixiv_getter --mode bookmarks
python -m pixiv_getter --mode following --speed slow
python -m pixiv_getter --mode user --id 12345
python -m pixiv_getter --mode bookmarks --dry-run
python -m pixiv_getter --mode bookmarks --dry-run --json-output --limit 5
```

## Optional Contributor Validation

```powershell
pytest tests -v
dotnet test gui/PixivGetterGui.Tests -c Release
python tools/ci/check_i18n_keys.py --repo-root .
```

## Notes

- `data/config.json` is local-only and should not be committed
- `downloads/`, `dist/`, and `artifacts/` are runtime / output directories
