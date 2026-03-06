from __future__ import annotations

from pixiv_getter.downloader import sanitize_filename


def test_sanitize_filename_removes_windows_reserved_chars() -> None:
    assert sanitize_filename('title:/\\*?"<>|name') == "title_________name"


def test_sanitize_filename_truncates_long_name() -> None:
    raw = "a" * 200
    assert len(sanitize_filename(raw, max_len=50)) == 50


def test_sanitize_filename_uses_fallback_on_blank_input() -> None:
    assert sanitize_filename("   ", fallback="default_name") == "default_name"
