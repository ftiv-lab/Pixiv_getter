from __future__ import annotations

from pathlib import Path
from typing import Any
from urllib.parse import urlparse

from .config import DEFAULT_RETRY_COUNT
from .rate_limiter import RateLimiter

INVALID_FILENAME_CHARS = set('\\/:*?"<>|')


def _classify_error(exc: Exception) -> str:
    """エラーを分類して対処しやすいカテゴリ名を返す."""
    exc_name = type(exc).__name__
    msg = str(exc).lower()

    if "timeout" in exc_name.lower() or "timeout" in msg:
        return "timeout"
    if "connectionerror" in exc_name.lower() or "connection" in msg:
        return "network"
    if any(code in msg for code in ("429", "rate limit", "too many")):
        return "rate_limit"
    if any(code in msg for code in ("403", "forbidden")):
        return "forbidden"
    if any(code in msg for code in ("404", "not found")):
        return "not_found"
    if any(code in msg for code in ("500", "502", "503", "504")):
        return "server_error"
    if "disk" in msg or "space" in msg or "errno 28" in msg:
        return "disk_full"
    return "unknown"


def sanitize_filename(name: str, max_len: int = 50, fallback: str = "untitled") -> str:
    cleaned = "".join("_" if (char in INVALID_FILENAME_CHARS or ord(char) < 32) else char for char in name)
    cleaned = cleaned.strip().rstrip(".")
    if not cleaned:
        cleaned = fallback
    return cleaned[:max_len]


def _suffix_from_url(url: str) -> str:
    parsed = urlparse(url)
    suffix = Path(parsed.path).suffix
    return suffix if suffix else ".jpg"


class Downloader:
    def __init__(
        self,
        api: Any,
        base_dir: Path,
        sleep_sec: float,
        rate_limiter: RateLimiter | None = None,
        dry_run: bool = False,
        skip_ugoira: bool = True,
        retry_count: int = DEFAULT_RETRY_COUNT,
        logger: Any = None,
    ):
        self.api = api
        self.base_dir = Path(base_dir)
        self.sleep_sec = sleep_sec
        self.rate_limiter = rate_limiter or RateLimiter()
        self.dry_run = dry_run
        self.skip_ugoira = skip_ugoira
        self.retry_count = max(1, int(retry_count))
        self.logger = logger

    def download_illust(self, illust: Any, downloaded_ids: set[int]) -> bool:
        illust_id = int(getattr(illust, "id"))
        if illust_id in downloaded_ids:
            return False

        illust_type = getattr(illust, "type", "")
        if self.skip_ugoira and illust_type == "ugoira":
            return False

        user = getattr(illust, "user", None)
        user_name = sanitize_filename(getattr(user, "name", "unknown_user"))
        title = sanitize_filename(getattr(illust, "title", "untitled"), max_len=60)

        user_dir = self.base_dir / user_name
        user_dir.mkdir(parents=True, exist_ok=True)

        page_count = int(getattr(illust, "page_count", 1) or 1)
        if page_count <= 1:
            downloaded = self._download_single_page(illust, user_dir, title)
        else:
            downloaded = self._download_multi_page(illust, user_dir, title)

        if downloaded:
            self.rate_limiter.wait(self.sleep_sec)
        return downloaded

    def _download_single_page(self, illust: Any, user_dir: Path, title: str) -> bool:
        single_meta = getattr(illust, "meta_single_page", None)
        url = getattr(single_meta, "original_image_url", None)
        if not url:
            return False

        suffix = _suffix_from_url(url)
        name = f"{illust.id}_{title}{suffix}"
        self._download_with_retry(url=url, target_dir=user_dir, name=name)
        return True

    def _download_multi_page(self, illust: Any, user_dir: Path, title: str) -> bool:
        illust_dir = user_dir / f"{illust.id}_{title}"
        illust_dir.mkdir(parents=True, exist_ok=True)

        downloaded_any = False
        for index, meta in enumerate(getattr(illust, "meta_pages", []), start=1):
            image_urls = getattr(meta, "image_urls", None)
            url = getattr(image_urls, "original", None)
            if not url:
                continue
            suffix = _suffix_from_url(url)
            name = f"p{index:03d}{suffix}"
            self._download_with_retry(url=url, target_dir=illust_dir, name=name)
            downloaded_any = True
        return downloaded_any

    def _download_with_retry(self, url: str, target_dir: Path, name: str | None = None) -> None:
        for attempt in range(self.retry_count):
            try:
                if not self.dry_run:
                    kwargs: dict[str, str] = {"path": str(target_dir)}
                    if name is not None:
                        kwargs["name"] = name
                    self.api.download(url, **kwargs)
                return
            except Exception as exc:  # pragma: no cover - branch tested via behavior
                error_type = _classify_error(exc)
                if self.logger is not None:
                    self.logger.warning(
                        "download_retry attempt=%s/%s category=%s error=%s url=%s",
                        attempt + 1, self.retry_count, error_type, exc, url,
                    )
                if attempt >= self.retry_count - 1:
                    if self.logger is not None:
                        self.logger.error(
                            "download_failed category=%s url=%s name=%s",
                            error_type, url, name,
                        )
                    raise
                self.rate_limiter.wait_with_backoff(
                    attempt=attempt,
                    base=1.0,
                    factor=2.0,
                    cap=8.0,
                    jitter=0.0,
                )

