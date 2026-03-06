from __future__ import annotations

import json
from pathlib import Path

from pixiv_getter.history import (
    add_downloaded_id,
    load_history,
    load_history_entries,
    save_history,
)


def test_load_history_missing_file_returns_empty_set(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    assert load_history(history_file) == set()


def test_save_and_load_history_round_trip(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    save_history({300, 100, 200}, history_file)
    assert load_history(history_file) == {100, 200, 300}


def test_add_downloaded_id_persists_without_duplicates(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    ids: set[int] = set()
    add_downloaded_id(12345, ids, history_file)
    add_downloaded_id(12345, ids, history_file)

    assert ids == {12345}
    assert load_history(history_file) == {12345}


# --- New: timestamp-aware history tests ---


def test_load_history_entries_missing_file_returns_empty(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    assert load_history_entries(history_file) == []


def test_load_history_entries_no_history_key(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    history_file.write_text('{"downloaded_ids": [100]}', encoding="utf-8")
    assert load_history_entries(history_file) == []


def test_load_history_entries_with_entries(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    payload = {
        "downloaded_ids": [100, 200],
        "history": [
            {"illust_id": 100, "downloaded_at": "2026-03-01T10:00:00+00:00"},
            {"illust_id": 200, "downloaded_at": "2026-03-02T12:00:00+00:00"},
        ],
    }
    history_file.write_text(json.dumps(payload), encoding="utf-8")
    entries = load_history_entries(history_file)
    assert len(entries) == 2
    assert entries[0]["illust_id"] == 100
    assert entries[1]["illust_id"] == 200
    assert entries[0]["downloaded_at"] == "2026-03-01T10:00:00+00:00"


def test_load_history_entries_skips_invalid(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    payload = {
        "downloaded_ids": [],
        "history": [
            {"illust_id": 100, "downloaded_at": "2026-03-01T10:00:00+00:00"},
            "not_a_dict",
            {"no_id_key": True},
            {"illust_id": "bad_type"},
        ],
    }
    history_file.write_text(json.dumps(payload), encoding="utf-8")
    entries = load_history_entries(history_file)
    assert len(entries) == 1
    assert entries[0]["illust_id"] == 100


def test_add_downloaded_id_creates_history_entry(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    ids: set[int] = set()
    add_downloaded_id(99999, ids, history_file)

    entries = load_history_entries(history_file)
    assert len(entries) == 1
    assert entries[0]["illust_id"] == 99999
    assert entries[0]["downloaded_at"]  # non-empty ISO string


def test_add_downloaded_id_appends_entries(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    ids: set[int] = set()
    add_downloaded_id(111, ids, history_file)
    add_downloaded_id(222, ids, history_file)

    entries = load_history_entries(history_file)
    assert len(entries) == 2
    assert entries[0]["illust_id"] == 111
    assert entries[1]["illust_id"] == 222


def test_add_duplicate_id_appends_history_entry(tmp_path: Path) -> None:
    """Even when the same ID is added twice, both history entries are recorded."""
    history_file = tmp_path / "history.json"
    ids: set[int] = set()
    add_downloaded_id(555, ids, history_file)
    add_downloaded_id(555, ids, history_file)

    # downloaded_ids remains deduplicated
    assert load_history(history_file) == {555}
    # But history has two entries (two download events)
    entries = load_history_entries(history_file)
    assert len(entries) == 2


def test_save_history_preserves_existing_entries(tmp_path: Path) -> None:
    """save_history without explicit history_entries preserves existing entries."""
    history_file = tmp_path / "history.json"
    payload = {
        "downloaded_ids": [100],
        "history": [
            {"illust_id": 100, "downloaded_at": "2026-01-01T00:00:00+00:00"},
        ],
    }
    history_file.write_text(json.dumps(payload), encoding="utf-8")

    # Save with different IDs but no explicit history_entries
    save_history({100, 200}, history_file)

    # History entries should be preserved
    entries = load_history_entries(history_file)
    assert len(entries) == 1
    assert entries[0]["illust_id"] == 100


def test_save_history_with_explicit_entries_overwrites(tmp_path: Path) -> None:
    history_file = tmp_path / "history.json"
    payload = {
        "downloaded_ids": [100],
        "history": [
            {"illust_id": 100, "downloaded_at": "2026-01-01T00:00:00+00:00"},
        ],
    }
    history_file.write_text(json.dumps(payload), encoding="utf-8")

    new_entries = [{"illust_id": 200, "downloaded_at": "2026-03-01T00:00:00+00:00"}]
    save_history({200}, history_file, history_entries=new_entries)

    entries = load_history_entries(history_file)
    assert len(entries) == 1
    assert entries[0]["illust_id"] == 200


def test_backward_compat_legacy_history_no_history_key(tmp_path: Path) -> None:
    """Legacy history.json with only downloaded_ids still works."""
    history_file = tmp_path / "history.json"
    history_file.write_text('{"downloaded_ids": [10, 20, 30]}', encoding="utf-8")

    ids = load_history(history_file)
    assert ids == {10, 20, 30}
    entries = load_history_entries(history_file)
    assert entries == []
