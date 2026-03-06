from __future__ import annotations

import json
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from .config import HISTORY_FILE


def _load_payload(path: Path) -> dict[str, Any]:
    """Load and validate history.json, returning a dict (or empty dict on error)."""
    if not path.exists():
        return {}
    try:
        payload = json.loads(path.read_text(encoding="utf-8"))
    except json.JSONDecodeError:
        return {}
    return payload if isinstance(payload, dict) else {}


def load_history(path: Path = HISTORY_FILE) -> set[int]:
    payload = _load_payload(path)
    downloaded = payload.get("downloaded_ids", [])
    if not isinstance(downloaded, list):
        return set()
    ids: set[int] = set()
    for value in downloaded:
        try:
            ids.add(int(value))
        except (TypeError, ValueError):
            continue
    return ids


def load_history_entries(path: Path = HISTORY_FILE) -> list[dict[str, Any]]:
    """Load the detailed history entries (with timestamps).

    Returns a list of dicts, each with ``illust_id`` (int) and
    ``downloaded_at`` (ISO-8601 string).  Entries without a valid
    ``illust_id`` are silently skipped.
    """
    payload = _load_payload(path)
    raw = payload.get("history", [])
    if not isinstance(raw, list):
        return []
    entries: list[dict[str, Any]] = []
    for item in raw:
        if not isinstance(item, dict):
            continue
        try:
            illust_id = int(item["illust_id"])
        except (KeyError, TypeError, ValueError):
            continue
        entries.append({
            "illust_id": illust_id,
            "downloaded_at": item.get("downloaded_at", ""),
        })
    return entries


def save_history(
    downloaded_ids: set[int],
    path: Path = HISTORY_FILE,
    *,
    history_entries: list[dict[str, Any]] | None = None,
) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    payload: dict[str, Any] = {
        "downloaded_ids": sorted(int(item) for item in downloaded_ids),
    }
    if history_entries is not None:
        payload["history"] = history_entries
    else:
        # Preserve existing history entries if present
        existing = _load_payload(path)
        if "history" in existing and isinstance(existing["history"], list):
            payload["history"] = existing["history"]
    path.write_text(
        json.dumps(payload, ensure_ascii=False, indent=2),
        encoding="utf-8",
    )


def add_downloaded_id(illust_id: int, downloaded_ids: set[int], path: Path = HISTORY_FILE) -> set[int]:
    iid = int(illust_id)
    downloaded_ids.add(iid)

    # Load existing history entries and append the new one
    existing_entries = load_history_entries(path)
    existing_entries.append({
        "illust_id": iid,
        "downloaded_at": datetime.now(timezone.utc).isoformat(),
    })

    save_history(downloaded_ids, path=path, history_entries=existing_entries)
    return downloaded_ids
