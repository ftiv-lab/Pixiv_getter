from __future__ import annotations

from typing import Any, Mapping

DEFAULT_LANGUAGE = "ja"
SUPPORTED_LANGUAGES = ("ja", "en")

_MESSAGES: dict[str, dict[str, str]] = {
    "ja": {
        "cli.parser.description": "Pixiv Getter CLI",
        "cli.help.setup": "refresh token を keyring に保存します。",
        "cli.help.mode": "ダウンロードモード。",
        "cli.help.id": "--mode user / illust 用の Pixiv ID。",
        "cli.help.user_id": "--mode bookmarks 用の自身の user id。",
        "cli.help.speed": "ダウンロード速度。",
        "cli.help.dry_run": "ファイルを書き込みません。",
        "cli.help.restrict": "Pixiv の公開範囲フィルタ。",
        "cli.help.retry_count": "画像ごとのリトライ回数。",
        "cli.help.limit": "処理する作品数上限 (0 = 無制限)。",
        "cli.help.json_output": "GUI連携向け JSON Lines を出力します。",
        "cli.help.config_get": "現在の config を JSON で出力して終了します。",
        "cli.help.config_set": "設定値を更新して終了します。",
        "cli.help.auth_status": "認証状態を確認して終了します。",
        "cli.help.history_get": "ダウンロード履歴を JSON で出力して終了します。",
        "cli.help.lang": "表示言語 (ja/en)。",
        "cli.disclaimer": "個人利用のみ。Pixiv規約と著作権を尊重してください。",
        "cli.error.invalid_config_set": "形式が不正です: {0} (KEY=VALUE を指定してください)",
        "cli.error.mode_required": "`--setup` 以外では `--mode` が必要です。",
        "cli.error.auth_failed": "認証に失敗しました: {0}",
        "cli.done.summary": "\n完了 total={0} downloaded={1} skipped={2} failed={3}",
        "cli.done.dry_run": "Dry-run のため履歴は更新されません。",
        "cli.setup.saved_token": "保存した refresh token: {0}",
        "auth.error.refresh_token_empty": "refresh_token が空です。",
        "auth.error.token_not_found": "refresh token が見つかりません。先に --setup を実行してください。",
        "auth.setup.title": "=== Pixiv Getter セットアップ ===",
        "auth.setup.hint": "`gppt login-headless` を実行し、refresh_token を貼り付けてください。",
        "auth.setup.prompt": "refresh_token > ",
        "auth.setup.no_token": "refresh token が入力されませんでした。",
        "mode.error.user_id_missing": "user id を特定できませんでした。--user-id を指定してください。",
        "mode.error.id_required": "--mode {0} には --id が必要です。",
        "mode.error.illust_not_found": "Illust {0} が見つかりません。",
    },
    "en": {
        "cli.parser.description": "Pixiv Getter CLI",
        "cli.help.setup": "Save refresh token to keyring.",
        "cli.help.mode": "Download mode.",
        "cli.help.id": "Pixiv user/illust id for --mode user or --mode illust.",
        "cli.help.user_id": "Own user id for --mode bookmarks.",
        "cli.help.speed": "Download speed profile.",
        "cli.help.dry_run": "Do not write any file.",
        "cli.help.restrict": "Pixiv restrict filter.",
        "cli.help.retry_count": "Retry count per image.",
        "cli.help.limit": "Max number of illusts to process (0 = unlimited).",
        "cli.help.json_output": "Emit JSON Lines events for GUI integration.",
        "cli.help.config_get": "Print current config as JSON and exit.",
        "cli.help.config_set": "Set config values and exit.",
        "cli.help.auth_status": "Check authentication status and exit.",
        "cli.help.history_get": "Print download history as JSON and exit.",
        "cli.help.lang": "UI language (ja/en).",
        "cli.disclaimer": "Personal-use only. Respect Pixiv terms and creators' copyrights.",
        "cli.error.invalid_config_set": "Invalid format: {0} (expected KEY=VALUE)",
        "cli.error.mode_required": "`--mode` is required unless `--setup` is used.",
        "cli.error.auth_failed": "Authentication failed: {0}",
        "cli.done.summary": "\nDone. total={0} downloaded={1} skipped={2} failed={3}",
        "cli.done.dry_run": "Dry-run mode: history is not updated.",
        "cli.setup.saved_token": "Saved refresh token: {0}",
        "auth.error.refresh_token_empty": "refresh_token is empty.",
        "auth.error.token_not_found": "Refresh token was not found. Run with --setup first.",
        "auth.setup.title": "=== Pixiv Getter Setup ===",
        "auth.setup.hint": "Run `gppt login-headless` and paste refresh_token.",
        "auth.setup.prompt": "refresh_token > ",
        "auth.setup.no_token": "No refresh token was provided.",
        "mode.error.user_id_missing": "Could not determine user id. Set --user-id explicitly.",
        "mode.error.id_required": "--mode {0} requires --id.",
        "mode.error.illust_not_found": "Illust {0} not found.",
    },
}


def normalize_language(lang: str | None) -> str:
    if not lang:
        return DEFAULT_LANGUAGE
    lowered = str(lang).strip().lower()
    if lowered in SUPPORTED_LANGUAGES:
        return lowered
    return DEFAULT_LANGUAGE


def resolve_language(cli_lang: str | None = None, config: Mapping[str, Any] | None = None) -> str:
    if cli_lang:
        return normalize_language(cli_lang)
    if config and isinstance(config.get("ui_language"), str):
        return normalize_language(config.get("ui_language"))
    return DEFAULT_LANGUAGE


def tr(key: str, lang: str | None = None, *args: object) -> str:
    normalized = normalize_language(lang)
    template = _MESSAGES.get(normalized, {}).get(key)
    if template is None:
        template = _MESSAGES[DEFAULT_LANGUAGE].get(key, key)
    if args:
        try:
            return template.format(*args)
        except Exception:
            return template
    return template
