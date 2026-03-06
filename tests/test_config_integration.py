"""config.json と CLI引数の優先順位統合テスト.

優先順位: CLI引数 > config.json > デフォルト値
"""
from __future__ import annotations

import json
import logging
from pathlib import Path
import uuid

from pixiv_getter.config import (
    ConfigLoadResult,
    DEFAULT_RETRY_COUNT,
    DEFAULT_SLEEP_PROFILE,
    SLEEP_PROFILES,
    load_config,
    load_config_result,
    resolve_download_dir,
    resolve_sleep_seconds,
    resolve_value,
    save_config,
)
from pixiv_getter import getter
from pixiv_getter.getter import build_parser
from pixiv_getter.logger import build_logger


def test_resolve_value_cli_wins_over_config():
    config = {"speed": "slow"}
    assert resolve_value("fast", config, "speed", "normal") == "fast"


def test_resolve_value_config_wins_over_default():
    config = {"speed": "slow"}
    assert resolve_value(None, config, "speed", "normal") == "slow"


def test_resolve_value_default_when_no_cli_no_config():
    assert resolve_value(None, {}, "speed", "normal") == "normal"


def test_resolve_value_config_none_falls_through_to_default():
    config = {"speed": None}
    assert resolve_value(None, config, "speed", "normal") == "normal"


def test_resolve_sleep_seconds_cli_override():
    assert resolve_sleep_seconds("fast", {"speed": "slow"}) == SLEEP_PROFILES["fast"]


def test_resolve_sleep_seconds_config_value():
    assert resolve_sleep_seconds(None, {"speed": "slow"}) == SLEEP_PROFILES["slow"]


def test_resolve_sleep_seconds_default():
    assert resolve_sleep_seconds(None, {}) == SLEEP_PROFILES[DEFAULT_SLEEP_PROFILE]


def test_resolve_sleep_seconds_invalid_falls_to_default():
    assert resolve_sleep_seconds("turbo", {}) == SLEEP_PROFILES[DEFAULT_SLEEP_PROFILE]


def test_load_config_from_file(tmp_path):
    cfg_path = tmp_path / "config.json"
    cfg_path.write_text(json.dumps({"speed": "fast", "retry_count": 5}), encoding="utf-8")
    result = load_config(cfg_path)
    assert result["speed"] == "fast"
    assert result["retry_count"] == 5


def test_load_config_missing_file(tmp_path):
    result = load_config(tmp_path / "noexist.json")
    assert result == {}


def test_load_config_result_uses_example_when_runtime_config_missing(tmp_path, monkeypatch):
    data_dir = tmp_path / "data"
    data_dir.mkdir()
    example_path = data_dir / "config.example.json"
    example_path.write_text(json.dumps({"speed": "slow", "ui_theme": "dark"}), encoding="utf-8")

    monkeypatch.chdir(tmp_path)
    result = load_config_result()

    assert result.config["speed"] == "slow"
    assert result.config["ui_theme"] == "dark"
    assert result.path == Path("data/config.example.json")
    assert result.issue is None


def test_load_config_result_does_not_hide_invalid_runtime_config_with_example_present(tmp_path, monkeypatch):
    data_dir = tmp_path / "data"
    data_dir.mkdir()
    runtime_path = data_dir / "config.json"
    example_path = data_dir / "config.example.json"
    runtime_path.write_text("{broken", encoding="utf-8")
    example_path.write_text(json.dumps({"speed": "slow"}), encoding="utf-8")

    monkeypatch.chdir(tmp_path)
    result = load_config_result()

    assert result.config == {}
    assert result.path == Path("data/config.json")
    assert result.issue == "invalid_json"


def test_load_config_invalid_json(tmp_path):
    cfg_path = tmp_path / "bad.json"
    cfg_path.write_text("{broken", encoding="utf-8")
    result = load_config(cfg_path)
    assert result == {}


def test_load_config_result_invalid_json_sets_issue(tmp_path):
    cfg_path = tmp_path / "bad.json"
    cfg_path.write_text("{broken", encoding="utf-8")

    result = load_config_result(cfg_path)

    assert result.config == {}
    assert result.path == cfg_path
    assert result.issue == "invalid_json"


def test_load_config_non_dict_json(tmp_path):
    cfg_path = tmp_path / "list.json"
    cfg_path.write_text("[1, 2, 3]", encoding="utf-8")
    result = load_config(cfg_path)
    assert result == {}


def test_load_config_result_non_dict_json_sets_issue(tmp_path):
    cfg_path = tmp_path / "list.json"
    cfg_path.write_text("[1, 2, 3]", encoding="utf-8")

    result = load_config_result(cfg_path)

    assert result.config == {}
    assert result.path == cfg_path
    assert result.issue == "non_mapping_json"


def test_resolve_value_retry_count_from_config():
    """retry_count も CLI > config > default の優先順位で解決される."""
    config = {"retry_count": 5}
    assert resolve_value(None, config, "retry_count", DEFAULT_RETRY_COUNT) == 5
    assert resolve_value(10, config, "retry_count", DEFAULT_RETRY_COUNT) == 10


def test_resolve_download_dir_uses_config_value():
    cfg = {"download_dir": r"O:\custom\pixiv_downloads"}
    assert resolve_download_dir(cfg) == Path(r"O:\custom\pixiv_downloads")


def test_resolve_download_dir_falls_back_to_default_on_blank():
    cfg = {"download_dir": "   "}
    assert resolve_download_dir(cfg) == Path("downloads")


def test_build_parser_defaults_allow_config_resolution():
    args = build_parser("en").parse_args(["--mode", "bookmarks"])

    assert args.speed is None
    assert args.dry_run is None
    assert args.retry_count is None
    assert args.limit is None


def test_build_parser_can_explicitly_disable_dry_run():
    args = build_parser("en").parse_args(["--mode", "bookmarks", "--no-dry-run"])

    assert args.dry_run is False


def test_build_logger_can_disable_console_output(tmp_path, capsys):
    logger_name = f"pixiv_getter_test_{uuid.uuid4().hex}"
    logfile = tmp_path / "pixiv_getter.log"

    logger = build_logger(name=logger_name, logfile=logfile, console_enabled=True)
    logger.warning("console enabled warning")
    first_capture = capsys.readouterr()

    logger = build_logger(name=logger_name, logfile=logfile, console_enabled=False)
    logger.warning("console disabled warning")
    second_capture = capsys.readouterr()

    assert "console enabled warning" in first_capture.err
    assert "console disabled warning" not in second_capture.err

    text = logfile.read_text(encoding="utf-8")
    assert "console enabled warning" in text
    assert "console disabled warning" in text


def test_save_config_writes_runtime_config_without_touching_example(tmp_path, monkeypatch):
    data_dir = tmp_path / "data"
    data_dir.mkdir()
    example_path = data_dir / "config.example.json"
    example_path.write_text(json.dumps({"speed": "slow"}), encoding="utf-8")

    monkeypatch.chdir(tmp_path)
    save_config({"speed": "fast", "dry_run": False})

    runtime_path = data_dir / "config.json"
    assert runtime_path.exists()
    assert json.loads(runtime_path.read_text(encoding="utf-8")) == {"speed": "fast", "dry_run": False}
    assert json.loads(example_path.read_text(encoding="utf-8")) == {"speed": "slow"}


def test_run_uses_runtime_defaults_when_no_cli_and_no_config(monkeypatch, capsys):
    fake_illusts = [
        type("Illust", (), {"id": 501, "title": "first"})(),
        type("Illust", (), {"id": 502, "title": "second"})(),
    ]
    instances: list[object] = []
    add_calls: list[int] = []

    class FakeDownloader:
        def __init__(self, **kwargs):
            self.kwargs = kwargs
            instances.append(self)

        def download_illust(self, illust, downloaded_ids):
            return True

    def fake_add_downloaded_id(illust_id: int, downloaded_ids: set[int]):
        add_calls.append(illust_id)
        downloaded_ids.add(illust_id)
        return downloaded_ids

    monkeypatch.setattr(getter, "create_api", lambda: type("Api", (), {"user_id": 1})())
    monkeypatch.setattr(getter, "PixivClient", lambda api: object())
    monkeypatch.setattr(
        getter,
        "_resolve_iterator_and_save_dir",
        lambda mode, args, api, client: (fake_illusts, "bookmarks"),
    )
    monkeypatch.setattr(getter, "Downloader", FakeDownloader)
    monkeypatch.setattr(getter, "load_history", lambda: set())
    monkeypatch.setattr(getter, "add_downloaded_id", fake_add_downloaded_id)
    monkeypatch.setattr(getter, "save_history", lambda history: None)
    monkeypatch.setattr(
        getter,
        "load_config_result",
        lambda: ConfigLoadResult({}, Path("data/config.json")),
    )
    monkeypatch.setattr(getter, "build_logger", lambda **kwargs: logging.getLogger("runtime_defaults_test"))

    args = getter.build_parser().parse_args(["--mode", "bookmarks", "--json-output"])
    exit_code = getter.run(args)

    assert exit_code == 0
    assert len(instances) == 1
    downloader = instances[0]
    assert downloader.kwargs["sleep_sec"] == SLEEP_PROFILES[DEFAULT_SLEEP_PROFILE]
    assert downloader.kwargs["dry_run"] is False
    assert downloader.kwargs["retry_count"] == DEFAULT_RETRY_COUNT
    assert add_calls == [501, 502]

    lines = [json.loads(line) for line in capsys.readouterr().out.strip().splitlines()]
    assert lines[0]["type"] == "start"
    assert lines[0]["speed"] == DEFAULT_SLEEP_PROFILE
    assert lines[0]["dry_run"] is False
    assert lines[0]["retry_count"] == DEFAULT_RETRY_COUNT
    assert lines[0]["limit"] == 0
    assert lines[-1]["type"] == "done"
    assert lines[-1]["total"] == 2


def test_run_config_get_logs_warning_without_polluting_stdout(monkeypatch, capsys):
    class FakeLogger:
        def __init__(self) -> None:
            self.warnings: list[str] = []

        def warning(self, msg, *args):
            self.warnings.append(msg % args if args else msg)

    fake_logger = FakeLogger()

    monkeypatch.setattr(
        getter,
        "load_config_result",
        lambda: ConfigLoadResult({}, Path("data/config.json"), issue="invalid_json"),
    )
    monkeypatch.setattr(getter, "build_logger", lambda **kwargs: fake_logger)

    args = getter.build_parser().parse_args(["--config-get"])
    exit_code = getter.run(args)
    captured = capsys.readouterr()

    assert exit_code == 0
    assert captured.err == ""
    assert json.loads(captured.out) == {}
    assert len(fake_logger.warnings) == 1
    assert "config_load_fallback" in fake_logger.warnings[0]
    assert "invalid_json" in fake_logger.warnings[0]
