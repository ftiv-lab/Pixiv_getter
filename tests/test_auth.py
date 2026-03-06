from __future__ import annotations

from unittest.mock import MagicMock

from pixiv_getter.auth import create_api, load_refresh_token, mask_secret, save_refresh_token
from pixiv_getter.config import APP_NAME, REFRESH_TOKEN_KEY


def test_mask_secret_masks_short_values() -> None:
    assert mask_secret("abcd1234", visible=4) == "***"


def test_mask_secret_keeps_edges_for_long_values() -> None:
    assert mask_secret("abcdefgh12345678", visible=4) == "abcd...5678"


def test_save_and_load_refresh_token_uses_keyring() -> None:
    fake_keyring = MagicMock()
    save_refresh_token("token-value", keyring_module=fake_keyring)
    fake_keyring.set_password.assert_called_once_with(APP_NAME, REFRESH_TOKEN_KEY, "token-value")

    fake_keyring.get_password.return_value = "token-value"
    loaded = load_refresh_token(keyring_module=fake_keyring)
    assert loaded == "token-value"


def test_create_api_authenticates_with_loaded_token() -> None:
    fake_keyring = MagicMock()
    fake_keyring.get_password.return_value = "refresh-token"
    fake_api = MagicMock()
    fake_factory = MagicMock(return_value=fake_api)

    api = create_api(keyring_module=fake_keyring, app_api_factory=fake_factory)

    assert api is fake_api
    fake_factory.assert_called_once()
    fake_api.auth.assert_called_once_with(refresh_token="refresh-token")


def test_create_api_raises_without_token() -> None:
    fake_keyring = MagicMock()
    fake_keyring.get_password.return_value = None
    fake_factory = MagicMock()

    try:
        create_api(keyring_module=fake_keyring, app_api_factory=fake_factory)
    except RuntimeError as exc:
        assert "Refresh token was not found" in str(exc)
    else:
        raise AssertionError("Expected RuntimeError when token is missing.")

