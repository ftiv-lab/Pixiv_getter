from __future__ import annotations

from pixiv_getter.rate_limiter import RateLimiter, backoff_seconds


def test_wait_calls_sleep_function() -> None:
    called: list[float] = []
    limiter = RateLimiter(sleep_func=called.append)
    limiter.wait(1.25)
    assert called == [1.25]


def test_wait_profile_uses_configured_speed() -> None:
    called: list[float] = []
    limiter = RateLimiter(sleep_func=called.append)
    delay = limiter.wait_profile("fast")
    assert delay == 0.5
    assert called == [0.5]


def test_backoff_seconds_exponential_series() -> None:
    assert backoff_seconds(attempt=0, base=1.0, factor=2.0, jitter=0.0) == 1.0
    assert backoff_seconds(attempt=1, base=1.0, factor=2.0, jitter=0.0) == 2.0
    assert backoff_seconds(attempt=2, base=1.0, factor=2.0, jitter=0.0) == 4.0


def test_backoff_seconds_respects_cap() -> None:
    assert backoff_seconds(attempt=5, base=1.0, factor=2.0, cap=8.0, jitter=0.0) == 8.0

