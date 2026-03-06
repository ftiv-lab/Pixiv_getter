from __future__ import annotations

import random
import time
from collections.abc import Callable

from .config import DEFAULT_SLEEP_PROFILE, SLEEP_PROFILES


def backoff_seconds(
    attempt: int,
    base: float = 1.0,
    factor: float = 2.0,
    cap: float = 60.0,
    jitter: float = 0.0,
    rng: random.Random | None = None,
) -> float:
    delay = base * (factor ** max(0, attempt))
    delay = min(delay, cap)
    if jitter > 0:
        randomizer = rng or random.Random()
        delay += randomizer.uniform(-jitter, jitter)
    return max(0.0, delay)


class RateLimiter:
    def __init__(self, sleep_func: Callable[[float], None] = time.sleep):
        self._sleep = sleep_func

    def wait(self, seconds: float) -> None:
        if seconds > 0:
            self._sleep(seconds)

    def wait_profile(self, profile: str | None) -> float:
        mode = profile if profile in SLEEP_PROFILES else DEFAULT_SLEEP_PROFILE
        delay = SLEEP_PROFILES[mode]
        self.wait(delay)
        return delay

    def wait_with_backoff(
        self,
        attempt: int,
        base: float = 1.0,
        factor: float = 2.0,
        cap: float = 60.0,
        jitter: float = 0.0,
    ) -> float:
        delay = backoff_seconds(
            attempt=attempt,
            base=base,
            factor=factor,
            cap=cap,
            jitter=jitter,
        )
        self.wait(delay)
        return delay

