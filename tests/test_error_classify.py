"""_classify_error のユニットテスト."""
from __future__ import annotations

from pixiv_getter.downloader import _classify_error


def test_timeout_error():
    assert _classify_error(TimeoutError("connection timed out")) == "timeout"


def test_connection_error():
    exc = ConnectionError("remote host unreachable")
    assert _classify_error(exc) == "network"


def test_rate_limit_429():
    exc = Exception("HTTP 429 Too Many Requests")
    assert _classify_error(exc) == "rate_limit"


def test_forbidden_403():
    exc = Exception("403 Forbidden")
    assert _classify_error(exc) == "forbidden"


def test_not_found_404():
    exc = Exception("HTTP 404 not found")
    assert _classify_error(exc) == "not_found"


def test_server_error_503():
    exc = Exception("503 Service Unavailable")
    assert _classify_error(exc) == "server_error"


def test_disk_full():
    exc = OSError("No space left on device (errno 28)")
    assert _classify_error(exc) == "disk_full"


def test_unknown_fallback():
    exc = RuntimeError("something weird happened")
    assert _classify_error(exc) == "unknown"
