from __future__ import annotations

from pathlib import Path

from pixiv_getter import getter
from pixiv_getter.config import ConfigLoadResult
from pixiv_getter.i18n import normalize_language, resolve_language, tr


def test_normalize_language_falls_back_to_ja() -> None:
    assert normalize_language("invalid") == "ja"
    assert normalize_language(None) == "ja"


def test_resolve_language_cli_takes_priority() -> None:
    config = {"ui_language": "ja"}
    assert resolve_language("en", config) == "en"


def test_resolve_language_uses_config_when_cli_missing() -> None:
    config = {"ui_language": "en"}
    assert resolve_language(None, config) == "en"


def test_tr_formats_message() -> None:
    actual = tr("cli.error.invalid_config_set", "en", "abc")
    assert "abc" in actual
    assert "expected KEY=VALUE" in actual


def test_tr_unknown_key_returns_key() -> None:
    assert tr("does.not.exist", "ja") == "does.not.exist"


def test_resolve_parser_language_prefers_cli_over_config(monkeypatch) -> None:
    monkeypatch.setattr(getter, "load_config", lambda: {"ui_language": "ja"})
    assert getter._resolve_parser_language(["--lang", "en"]) == "en"


def test_resolve_parser_language_uses_config_when_cli_missing(monkeypatch) -> None:
    monkeypatch.setattr(getter, "load_config", lambda: {"ui_language": "en"})
    assert getter._resolve_parser_language([]) == "en"


def test_run_mode_required_uses_config_language(monkeypatch, capsys) -> None:
    monkeypatch.setattr(
        getter,
        "load_config_result",
        lambda: ConfigLoadResult({"ui_language": "en"}, Path("data/config.json")),
    )
    args = getter.build_parser("en").parse_args([])
    exit_code = getter.run(args)
    assert exit_code == 2
    assert "`--mode` is required unless `--setup` is used." in capsys.readouterr().out


def test_run_setup_uses_resolved_language(monkeypatch, capsys) -> None:
    monkeypatch.setattr(
        getter,
        "load_config_result",
        lambda: ConfigLoadResult({"ui_language": "ja"}, Path("data/config.json")),
    )
    called: dict[str, str | None] = {"lang": None}

    def fake_setup_interactive(*args, **kwargs):
        called["lang"] = kwargs.get("lang")
        return "abcd...wxyz"

    monkeypatch.setattr(getter, "setup_interactive", fake_setup_interactive)

    args = getter.build_parser("ja").parse_args(["--setup", "--lang", "en"])
    exit_code = getter.run(args)

    assert exit_code == 0
    assert called["lang"] == "en"
    assert "Saved refresh token: abcd...wxyz" in capsys.readouterr().out
