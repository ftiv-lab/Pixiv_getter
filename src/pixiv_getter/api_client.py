from __future__ import annotations

from collections.abc import Iterator
from typing import Any


class PixivClient:
    def __init__(self, api: Any):
        self.api = api

    def iter_bookmarks(self, user_id: int, restrict: str = "private") -> Iterator[Any]:
        next_url = None
        while True:
            if next_url:
                result = self.api.user_bookmarks_illust(**self.api.parse_qs(next_url))
            else:
                result = self.api.user_bookmarks_illust(user_id, restrict=restrict)
            for illust in getattr(result, "illusts", []):
                yield illust
            next_url = getattr(result, "next_url", None)
            if not next_url:
                break

    def iter_following(self, restrict: str = "public") -> Iterator[Any]:
        next_url = None
        while True:
            if next_url:
                result = self.api.illust_follow(**self.api.parse_qs(next_url))
            else:
                result = self.api.illust_follow(restrict=restrict)
            for illust in getattr(result, "illusts", []):
                yield illust
            next_url = getattr(result, "next_url", None)
            if not next_url:
                break

    def get_illust_detail(self, illust_id: int) -> Any | None:
        """Fetch a single illust by ID. Returns the illust object or None."""
        result = self.api.illust_detail(illust_id)
        return getattr(result, "illust", None)

    def iter_user_illusts(self, user_id: int) -> Iterator[Any]:
        next_url = None
        while True:
            if next_url:
                result = self.api.user_illusts(**self.api.parse_qs(next_url))
            else:
                result = self.api.user_illusts(user_id)
            for illust in getattr(result, "illusts", []):
                yield illust
            next_url = getattr(result, "next_url", None)
            if not next_url:
                break

