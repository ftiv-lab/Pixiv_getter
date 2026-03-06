from __future__ import annotations

import json
import logging
from pathlib import Path
from types import SimpleNamespace

from pixiv_getter import getter
from pixiv_getter.config import ConfigLoadResult


def test_json_output_emits_start_progress_done(monkeypatch, capsys) -> None:
    fake_illust = SimpleNamespace(id=100, title="sample title")

    class FakeDownloader:
        def __init__(self, **kwargs):
            self.kwargs = kwargs

        def download_illust(self, illust, downloaded_ids):
            return True

    monkeypatch.setattr(getter, "create_api", lambda: SimpleNamespace(user_id=1))
    monkeypatch.setattr(getter, "PixivClient", lambda api: object())
    monkeypatch.setattr(
        getter,
        "_resolve_iterator_and_save_dir",
        lambda mode, args, api, client: ([fake_illust], "bookmarks"),
    )
    monkeypatch.setattr(getter, "Downloader", FakeDownloader)
    monkeypatch.setattr(getter, "load_history", lambda: set())
    monkeypatch.setattr(getter, "save_history", lambda history: None)
    monkeypatch.setattr(
        getter,
        "load_config_result",
        lambda: ConfigLoadResult({}, Path("data/config.json")),
    )
    monkeypatch.setattr(getter, "build_logger", lambda **kwargs: logging.getLogger("json_output_test"))

    args = getter.build_parser().parse_args(
        ["--mode", "bookmarks", "--dry-run", "--json-output", "--limit", "1"]
    )
    exit_code = getter.run(args)

    assert exit_code == 0
    lines = [json.loads(line) for line in capsys.readouterr().out.strip().splitlines()]
    assert [item["type"] for item in lines] == ["start", "progress", "done"]
    assert lines[1]["status"] == "downloaded"
    assert lines[2]["dry_run"] is True


def test_json_output_emits_error_on_auth_failure(monkeypatch, capsys) -> None:
    monkeypatch.setattr(
        getter,
        "load_config_result",
        lambda: ConfigLoadResult({}, Path("data/config.json")),
    )
    monkeypatch.setattr(getter, "build_logger", lambda **kwargs: logging.getLogger("json_output_test_error"))

    def raise_auth_error():
        raise RuntimeError("token missing")

    monkeypatch.setattr(getter, "create_api", raise_auth_error)

    args = getter.build_parser().parse_args(["--mode", "bookmarks", "--json-output"])
    exit_code = getter.run(args)

    assert exit_code == 1
    lines = [json.loads(line) for line in capsys.readouterr().out.strip().splitlines()]
    assert len(lines) == 1
    assert lines[0]["type"] == "error"
    assert lines[0]["stage"] == "auth"


def test_run_uses_download_dir_from_config(monkeypatch) -> None:
    fake_illust = SimpleNamespace(id=101, title="config target")
    instances: list[object] = []

    class FakeDownloader:
        def __init__(self, **kwargs):
            self.kwargs = kwargs
            instances.append(self)

        def download_illust(self, illust, downloaded_ids):
            return False

    monkeypatch.setattr(getter, "create_api", lambda: SimpleNamespace(user_id=1))
    monkeypatch.setattr(getter, "PixivClient", lambda api: object())
    monkeypatch.setattr(
        getter,
        "_resolve_iterator_and_save_dir",
        lambda mode, args, api, client: ([fake_illust], "bookmarks"),
    )
    monkeypatch.setattr(getter, "Downloader", FakeDownloader)
    monkeypatch.setattr(getter, "load_history", lambda: set())
    monkeypatch.setattr(getter, "save_history", lambda history: None)
    monkeypatch.setattr(
        getter,
        "load_config_result",
        lambda: ConfigLoadResult(
            {"download_dir": r"O:\pixiv_custom_dir", "speed": "normal", "retry_count": 3},
            Path("data/config.json"),
        ),
    )
    monkeypatch.setattr(getter, "build_logger", lambda **kwargs: logging.getLogger("download_dir_test"))

    args = getter.build_parser().parse_args(["--mode", "bookmarks", "--limit", "1"])
    exit_code = getter.run(args)

    assert exit_code == 0
    assert len(instances) == 1
    downloader = instances[0]
    assert downloader.kwargs["base_dir"] == Path(r"O:\pixiv_custom_dir") / "bookmarks"


def test_non_dry_run_uses_add_downloaded_id(monkeypatch) -> None:
    fake_illust = SimpleNamespace(id=202, title="timestamp target")
    add_calls: list[int] = []
    save_calls = 0

    class FakeDownloader:
        def __init__(self, **kwargs):
            self.kwargs = kwargs

        def download_illust(self, illust, downloaded_ids):
            return True

    def fake_add_downloaded_id(illust_id: int, downloaded_ids: set[int]):
        add_calls.append(illust_id)
        downloaded_ids.add(illust_id)
        return downloaded_ids

    def fake_save_history(_history):
        nonlocal save_calls
        save_calls += 1

    monkeypatch.setattr(getter, "create_api", lambda: SimpleNamespace(user_id=1))
    monkeypatch.setattr(getter, "PixivClient", lambda api: object())
    monkeypatch.setattr(
        getter,
        "_resolve_iterator_and_save_dir",
        lambda mode, args, api, client: ([fake_illust], "bookmarks"),
    )
    monkeypatch.setattr(getter, "Downloader", FakeDownloader)
    monkeypatch.setattr(getter, "load_history", lambda: set())
    monkeypatch.setattr(getter, "add_downloaded_id", fake_add_downloaded_id)
    monkeypatch.setattr(getter, "save_history", fake_save_history)
    monkeypatch.setattr(
        getter,
        "load_config_result",
        lambda: ConfigLoadResult({}, Path("data/config.json")),
    )
    monkeypatch.setattr(getter, "build_logger", lambda **kwargs: logging.getLogger("add_downloaded_id_test"))

    args = getter.build_parser().parse_args(["--mode", "bookmarks", "--limit", "1"])
    exit_code = getter.run(args)

    assert exit_code == 0
    assert add_calls == [202]
    assert save_calls == 0


def test_run_uses_speed_dry_run_retry_count_and_limit_from_config(monkeypatch, capsys) -> None:
    fake_illusts = [
        SimpleNamespace(id=301, title="first"),
        SimpleNamespace(id=302, title="second"),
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

    monkeypatch.setattr(getter, "create_api", lambda: SimpleNamespace(user_id=1))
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
        lambda: ConfigLoadResult(
            {"speed": "slow", "dry_run": True, "retry_count": 7, "default_limit": 1},
            Path("data/config.json"),
        ),
    )
    monkeypatch.setattr(getter, "build_logger", lambda **kwargs: logging.getLogger("config_resolution_test"))

    args = getter.build_parser().parse_args(["--mode", "bookmarks", "--json-output"])
    exit_code = getter.run(args)

    assert exit_code == 0
    assert len(instances) == 1
    downloader = instances[0]
    assert downloader.kwargs["sleep_sec"] == getter.SLEEP_PROFILES["slow"]
    assert downloader.kwargs["dry_run"] is True
    assert downloader.kwargs["retry_count"] == 7
    assert add_calls == []

    lines = [json.loads(line) for line in capsys.readouterr().out.strip().splitlines()]
    assert lines[0]["type"] == "start"
    assert lines[0]["speed"] == "slow"
    assert lines[0]["dry_run"] is True
    assert lines[0]["retry_count"] == 7
    assert lines[0]["limit"] == 1
    assert lines[1]["processed"] == 1
    assert lines[2]["dry_run"] is True


def test_cli_values_override_config_at_runtime(monkeypatch, capsys) -> None:
    fake_illusts = [
        SimpleNamespace(id=401, title="first"),
        SimpleNamespace(id=402, title="second"),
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

    monkeypatch.setattr(getter, "create_api", lambda: SimpleNamespace(user_id=1))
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
        lambda: ConfigLoadResult(
            {"speed": "slow", "dry_run": True, "retry_count": 7, "default_limit": 1},
            Path("data/config.json"),
        ),
    )
    monkeypatch.setattr(getter, "build_logger", lambda **kwargs: logging.getLogger("cli_override_test"))

    args = getter.build_parser().parse_args(
        [
            "--mode",
            "bookmarks",
            "--json-output",
            "--speed",
            "fast",
            "--no-dry-run",
            "--retry-count",
            "9",
            "--limit",
            "2",
        ]
    )
    exit_code = getter.run(args)

    assert exit_code == 0
    assert len(instances) == 1
    downloader = instances[0]
    assert downloader.kwargs["sleep_sec"] == getter.SLEEP_PROFILES["fast"]
    assert downloader.kwargs["dry_run"] is False
    assert downloader.kwargs["retry_count"] == 9
    assert add_calls == [401, 402]

    lines = [json.loads(line) for line in capsys.readouterr().out.strip().splitlines()]
    assert lines[0]["type"] == "start"
    assert lines[0]["speed"] == "fast"
    assert lines[0]["dry_run"] is False
    assert lines[0]["retry_count"] == 9
    assert lines[0]["limit"] == 2
    assert lines[-1]["type"] == "done"
    assert lines[-1]["total"] == 2
    assert lines[-1]["dry_run"] is False
