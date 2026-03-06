from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Mapping

APP_NAME = "pixiv_getter"
REFRESH_TOKEN_KEY = "refresh_token"

DATA_DIR = Path("data")
LOG_DIR = DATA_DIR / "logs"
LOG_FILE = LOG_DIR / "pixiv_getter.log"
HISTORY_FILE = DATA_DIR / "history.json"
CONFIG_FILE = DATA_DIR / "config.json"
CONFIG_EXAMPLE_FILE = DATA_DIR / "config.example.json"
DOWNLOAD_DIR = Path("downloads")

SLEEP_PROFILES: dict[str, float] = {
    "fast": 0.5,
    "normal": 1.5,
    "slow": 3.0,
}
DEFAULT_SLEEP_PROFILE = "normal"
DEFAULT_RETRY_COUNT = 3


@dataclass(frozen=True)
class ConfigLoadResult:
    config: dict[str, Any]
    path: Path
    issue: str | None = None


def _load_json_mapping(path: Path) -> ConfigLoadResult:
    try:
        payload = json.loads(path.read_text(encoding="utf-8"))
    except json.JSONDecodeError:
        return ConfigLoadResult({}, path, issue="invalid_json")

    if not isinstance(payload, dict):
        return ConfigLoadResult({}, path, issue="non_mapping_json")

    return ConfigLoadResult(payload, path)


def load_config_result(path: Path = CONFIG_FILE, fallback_path: Path | None = None) -> ConfigLoadResult:
    if not path.exists():
        if fallback_path is None and path == CONFIG_FILE:
            fallback_path = CONFIG_EXAMPLE_FILE

        if fallback_path is not None and fallback_path.exists():
            return _load_json_mapping(fallback_path)

        return ConfigLoadResult({}, path)

    return _load_json_mapping(path)


def load_config(path: Path = CONFIG_FILE) -> dict[str, Any]:
    return load_config_result(path).config


def save_config(config: dict[str, Any], path: Path = CONFIG_FILE) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(config, indent=2, ensure_ascii=False), encoding="utf-8")


def resolve_value(cli_value: Any, config: Mapping[str, Any], key: str, default: Any) -> Any:
    if cli_value is not None:
        return cli_value
    if key in config and config[key] is not None:
        return config[key]
    return default


def resolve_sleep_seconds(speed: str | None, config: Mapping[str, Any] | None = None) -> float:
    cfg = config or {}
    selected = resolve_value(speed, cfg, "speed", DEFAULT_SLEEP_PROFILE)
    if selected not in SLEEP_PROFILES:
        selected = DEFAULT_SLEEP_PROFILE
    return SLEEP_PROFILES[selected]


def resolve_download_dir(config: Mapping[str, Any] | None = None) -> Path:
    cfg = config or {}
    raw_dir = cfg.get("download_dir")
    if isinstance(raw_dir, str):
        trimmed = raw_dir.strip()
        if trimmed:
            return Path(trimmed)
    return DOWNLOAD_DIR
