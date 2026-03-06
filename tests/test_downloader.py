from __future__ import annotations

from types import SimpleNamespace
from unittest.mock import MagicMock

from pixiv_getter.downloader import Downloader


def _single_illust(
    illust_id: int = 1,
    title: str = "sample",
    user_name: str = "artist",
    image_url: str = "https://i.pximg.net/img-original/img/2026/01/01/00/00/00/1_p0.jpg",
    illust_type: str = "illust",
):
    return SimpleNamespace(
        id=illust_id,
        type=illust_type,
        title=title,
        page_count=1,
        user=SimpleNamespace(name=user_name),
        meta_single_page=SimpleNamespace(original_image_url=image_url),
        meta_pages=[],
    )


def _multi_illust(
    illust_id: int = 2,
    title: str = "series",
    user_name: str = "artist",
):
    return SimpleNamespace(
        id=illust_id,
        type="manga",
        title=title,
        page_count=2,
        user=SimpleNamespace(name=user_name),
        meta_single_page=SimpleNamespace(original_image_url=None),
        meta_pages=[
            SimpleNamespace(
                image_urls=SimpleNamespace(
                    original="https://i.pximg.net/img-original/img/2026/01/01/00/00/00/2_p0.png"
                )
            ),
            SimpleNamespace(
                image_urls=SimpleNamespace(
                    original="https://i.pximg.net/img-original/img/2026/01/01/00/00/00/2_p1.png"
                )
            ),
        ],
    )


def test_skip_when_already_downloaded(tmp_path) -> None:
    api = MagicMock()
    limiter = MagicMock()
    downloader = Downloader(api=api, base_dir=tmp_path, sleep_sec=1.0, rate_limiter=limiter)
    illust = _single_illust(illust_id=10)

    result = downloader.download_illust(illust, downloaded_ids={10})

    assert result is False
    api.download.assert_not_called()
    limiter.wait.assert_not_called()


def test_skip_ugoira_in_phase1(tmp_path) -> None:
    api = MagicMock()
    limiter = MagicMock()
    downloader = Downloader(api=api, base_dir=tmp_path, sleep_sec=1.0, rate_limiter=limiter)
    illust = _single_illust(illust_id=11, illust_type="ugoira")

    result = downloader.download_illust(illust, downloaded_ids=set())

    assert result is False
    api.download.assert_not_called()
    limiter.wait.assert_not_called()


def test_download_single_image_calls_api_once(tmp_path) -> None:
    api = MagicMock()
    limiter = MagicMock()
    downloader = Downloader(api=api, base_dir=tmp_path, sleep_sec=1.0, rate_limiter=limiter)
    illust = _single_illust(illust_id=12, title='bad:/title')

    result = downloader.download_illust(illust, downloaded_ids=set())

    assert result is True
    assert api.download.call_count == 1
    kwargs = api.download.call_args.kwargs
    assert kwargs["path"].endswith("artist")
    assert kwargs["name"].startswith("12_bad__title")
    assert kwargs["name"].endswith(".jpg")
    limiter.wait.assert_called_once_with(1.0)


def test_download_multi_page_calls_api_for_each_page(tmp_path) -> None:
    api = MagicMock()
    limiter = MagicMock()
    downloader = Downloader(api=api, base_dir=tmp_path, sleep_sec=1.0, rate_limiter=limiter)
    illust = _multi_illust(illust_id=13)

    result = downloader.download_illust(illust, downloaded_ids=set())

    assert result is True
    assert api.download.call_count == 2
    first_name = api.download.call_args_list[0].kwargs["name"]
    second_name = api.download.call_args_list[1].kwargs["name"]
    assert first_name == "p001.png"
    assert second_name == "p002.png"
    limiter.wait.assert_called_once_with(1.0)


def test_dry_run_does_not_call_api_download(tmp_path) -> None:
    api = MagicMock()
    limiter = MagicMock()
    downloader = Downloader(
        api=api,
        base_dir=tmp_path,
        sleep_sec=1.0,
        rate_limiter=limiter,
        dry_run=True,
    )
    illust = _single_illust(illust_id=14)

    result = downloader.download_illust(illust, downloaded_ids=set())

    assert result is True
    api.download.assert_not_called()
    limiter.wait.assert_called_once_with(1.0)

