from __future__ import annotations

from collections.abc import Callable
from typing import Any

import keyring
from pixivpy3 import AppPixivAPI

from .config import APP_NAME, REFRESH_TOKEN_KEY
from .i18n import tr


def mask_secret(secret: str | None, visible: int = 4) -> str:
    if not secret:
        return "***"
    if len(secret) <= visible * 2:
        return "***"
    return f"{secret[:visible]}...{secret[-visible:]}"


def save_refresh_token(
    refresh_token: str,
    service_name: str = APP_NAME,
    key_name: str = REFRESH_TOKEN_KEY,
    keyring_module: Any = keyring,
) -> None:
    if not refresh_token:
        raise ValueError(tr("auth.error.refresh_token_empty", "en"))
    keyring_module.set_password(service_name, key_name, refresh_token)


def load_refresh_token(
    service_name: str = APP_NAME,
    key_name: str = REFRESH_TOKEN_KEY,
    keyring_module: Any = keyring,
) -> str | None:
    token = keyring_module.get_password(service_name, key_name)
    return token if token else None


def create_api(
    refresh_token: str | None = None,
    service_name: str = APP_NAME,
    key_name: str = REFRESH_TOKEN_KEY,
    keyring_module: Any = keyring,
    app_api_factory: Callable[[], AppPixivAPI] = AppPixivAPI,
) -> AppPixivAPI:
    token = refresh_token or load_refresh_token(
        service_name=service_name,
        key_name=key_name,
        keyring_module=keyring_module,
    )
    if not token:
        raise RuntimeError(tr("auth.error.token_not_found", "en"))

    api = app_api_factory()
    api.auth(refresh_token=token)
    return api


def setup_interactive(
    input_func: Callable[[str], str] = input,
    save_func: Callable[[str], None] = save_refresh_token,
    *,
    lang: str = "ja",
) -> str:
    print(tr("auth.setup.title", lang))
    print(tr("auth.setup.hint", lang))
    token = input_func(tr("auth.setup.prompt", lang)).strip()
    if not token:
        raise RuntimeError(tr("auth.setup.no_token", lang))
    save_func(token)
    return mask_secret(token)
