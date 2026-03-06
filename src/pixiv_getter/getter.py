from __future__ import annotations

import argparse
import json
import logging
from collections.abc import Iterable
from datetime import datetime, timezone
from typing import Any

from tqdm import tqdm

from .api_client import PixivClient
from .auth import create_api, setup_interactive
from .config import (
    ConfigLoadResult,
    DEFAULT_RETRY_COUNT,
    DEFAULT_SLEEP_PROFILE,
    SLEEP_PROFILES,
    load_config,
    load_config_result,
    resolve_download_dir,
    resolve_sleep_seconds,
    resolve_value,
    save_config,
)
from .downloader import Downloader, _classify_error
from .history import add_downloaded_id, load_history, load_history_entries, save_history
from .i18n import SUPPORTED_LANGUAGES, resolve_language, tr
from .logger import build_logger


def build_parser(lang: str = "en") -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=tr("cli.parser.description", lang))
    parser.add_argument("--setup", action="store_true", help=tr("cli.help.setup", lang))
    parser.add_argument("--mode", choices=["bookmarks", "following", "user", "illust"], help=tr("cli.help.mode", lang))
    parser.add_argument("--id", type=int, help=tr("cli.help.id", lang))
    parser.add_argument("--user-id", type=int, help=tr("cli.help.user_id", lang))
    parser.add_argument("--speed", choices=list(SLEEP_PROFILES), default=None, help=tr("cli.help.speed", lang))
    dry_run_group = parser.add_mutually_exclusive_group()
    dry_run_group.add_argument("--dry-run", action="store_true", dest="dry_run", default=None, help=tr("cli.help.dry_run", lang))
    dry_run_group.add_argument("--no-dry-run", action="store_false", dest="dry_run", help=argparse.SUPPRESS)
    parser.add_argument("--restrict", choices=["public", "private"], help=tr("cli.help.restrict", lang))
    parser.add_argument("--retry-count", type=int, default=None, help=tr("cli.help.retry_count", lang))
    parser.add_argument("--limit", type=int, default=None, help=tr("cli.help.limit", lang))
    parser.add_argument("--json-output", action="store_true", help=tr("cli.help.json_output", lang))
    parser.add_argument("--config-get", action="store_true", help=tr("cli.help.config_get", lang))
    parser.add_argument("--config-set", nargs="*", metavar="KEY=VALUE", help=tr("cli.help.config_set", lang))
    parser.add_argument("--auth-status", action="store_true", help=tr("cli.help.auth_status", lang))
    parser.add_argument("--history-get", action="store_true", help=tr("cli.help.history_get", lang))
    parser.add_argument("--lang", choices=list(SUPPORTED_LANGUAGES), help=tr("cli.help.lang", lang))
    return parser


def _resolve_restrict(mode: str, restrict: str | None) -> str:
    if restrict:
        return restrict
    if mode == "bookmarks":
        return "private"
    return "public"


def _resolve_iterator_and_save_dir(
    mode: str,
    args: argparse.Namespace,
    api: Any,
    client: PixivClient,
) -> tuple[Iterable[Any], str]:
    lang = getattr(args, "_resolved_lang", resolve_language(getattr(args, "lang", None), None))
    restrict = _resolve_restrict(mode, args.restrict)

    if mode == "bookmarks":
        user_id = args.user_id if args.user_id is not None else getattr(api, "user_id", None)
        if user_id is None:
            raise ValueError(tr("mode.error.user_id_missing", lang))
        return client.iter_bookmarks(int(user_id), restrict=restrict), "bookmarks"

    if mode == "following":
        return client.iter_following(restrict=restrict), "following"

    if args.id is None:
        raise ValueError(tr("mode.error.id_required", lang, mode))

    if mode == "illust":
        illust = client.get_illust_detail(int(args.id))
        if illust is None:
            raise ValueError(tr("mode.error.illust_not_found", lang, args.id))
        return iter([illust]), f"illusts/{args.id}"

    return client.iter_user_illusts(int(args.id)), f"users/{args.id}"


def print_disclaimer(lang: str) -> None:
    print(tr("cli.disclaimer", lang))


def _emit_json_event(enabled: bool, event_type: str, **payload: Any) -> None:
    if not enabled:
        return
    event = {
        "type": event_type,
        "timestamp": datetime.now(timezone.utc).isoformat(),
    }
    event.update(payload)
    print(json.dumps(event, ensure_ascii=False), flush=True)


def _disable_console_logging(logger: logging.Logger) -> None:
    for handler in list(logger.handlers):
        if isinstance(handler, logging.StreamHandler) and not isinstance(handler, logging.FileHandler):
            logger.removeHandler(handler)


def _resolve_speed_profile(cli_speed: str | None, config: dict[str, Any]) -> str:
    selected = resolve_value(cli_speed, config, "speed", DEFAULT_SLEEP_PROFILE)
    if not isinstance(selected, str) or selected not in SLEEP_PROFILES:
        return DEFAULT_SLEEP_PROFILE
    return selected


def _resolve_retry_count(cli_retry_count: int | None, config: dict[str, Any]) -> int:
    resolved = resolve_value(cli_retry_count, config, "retry_count", DEFAULT_RETRY_COUNT)
    try:
        return int(resolved)
    except (TypeError, ValueError):
        return DEFAULT_RETRY_COUNT


def _resolve_dry_run(cli_dry_run: bool | None, config: dict[str, Any]) -> bool:
    resolved = resolve_value(cli_dry_run, config, "dry_run", False)
    if isinstance(resolved, str):
        lowered = resolved.strip().lower()
        if lowered in {"true", "1", "yes", "on"}:
            return True
        if lowered in {"false", "0", "no", "off"}:
            return False
    return bool(resolved)


def _resolve_limit(cli_limit: int | None, config: dict[str, Any]) -> int | None:
    resolved = resolve_value(cli_limit, config, "default_limit", 0)
    try:
        limit = int(resolved)
    except (TypeError, ValueError):
        return None
    return limit if limit > 0 else None


def _is_machine_mode(args: argparse.Namespace) -> bool:
    return bool(args.json_output or args.config_get or args.auth_status or args.history_get)


def _log_config_load_warning(logger: logging.Logger, result: ConfigLoadResult) -> None:
    if not result.issue:
        return

    logger.warning(
        "config_load_fallback path=%s reason=%s action=defaults_used",
        result.path,
        result.issue,
    )


def run(args: argparse.Namespace) -> int:
    config_result = load_config_result()
    config = config_result.config
    lang = resolve_language(getattr(args, "lang", None), config)
    setattr(args, "_resolved_lang", lang)
    machine_mode = _is_machine_mode(args)
    logger = build_logger(console_enabled=not machine_mode)
    _log_config_load_warning(logger, config_result)

    if args.config_get:
        print(json.dumps(config, indent=2, ensure_ascii=False), flush=True)
        return 0

    if args.config_set:
        for pair in args.config_set:
            if "=" not in pair:
                print(tr("cli.error.invalid_config_set", lang, pair), flush=True)
                return 2
            key, value = pair.split("=", 1)
            # Auto-convert values
            if value.lower() in ("true", "false"):
                config[key] = value.lower() == "true"
            elif value.isdigit():
                config[key] = int(value)
            elif value.replace(".", "", 1).isdigit():
                config[key] = float(value)
            else:
                config[key] = value
        save_config(config)
        print(json.dumps(config, indent=2, ensure_ascii=False), flush=True)
        return 0

    if args.auth_status:
        from .auth import load_refresh_token, mask_secret

        token = load_refresh_token()
        status = {
            "authenticated": token is not None,
            "token_masked": mask_secret(token) if token else None,
        }
        print(json.dumps(status, ensure_ascii=False), flush=True)
        return 0

    if args.history_get:
        ids = sorted(load_history())
        entries = load_history_entries()
        result = {
            "downloaded_ids": ids,
            "history": entries,
            "total": len(ids),
        }
        print(json.dumps(result, ensure_ascii=False, indent=2), flush=True)
        return 0

    if args.setup:
        masked = setup_interactive(lang=lang)
        print(tr("cli.setup.saved_token", lang, masked))
        return 0

    if not args.mode:
        mode_required = tr("cli.error.mode_required", lang)
        _emit_json_event(
            args.json_output,
            "error",
            stage="validation",
            category="arguments",
            message=mode_required,
        )
        if not args.json_output:
            print(mode_required)
        return 2

    if not args.json_output:
        print_disclaimer(lang)

    try:
        api = create_api()
    except Exception as exc:
        _emit_json_event(
            args.json_output,
            "error",
            stage="auth",
            category="authentication",
            message=str(exc),
        )
        if not args.json_output:
            print(tr("cli.error.auth_failed", lang, exc))
        return 1

    client = PixivClient(api)
    try:
        iterator, mode_dir = _resolve_iterator_and_save_dir(args.mode, args, api, client)
    except ValueError as exc:
        _emit_json_event(
            args.json_output,
            "error",
            stage="validation",
            category="arguments",
            message=str(exc),
        )
        if not args.json_output:
            print(str(exc))
        return 2

    history = load_history()
    download_root = resolve_download_dir(config)
    resolved_speed = _resolve_speed_profile(args.speed, config)
    sleep_sec = resolve_sleep_seconds(resolved_speed, {})
    retry_count = _resolve_retry_count(args.retry_count, config)
    dry_run = _resolve_dry_run(args.dry_run, config)
    limit = _resolve_limit(args.limit, config)
    downloader = Downloader(
        api=api,
        base_dir=download_root / mode_dir,
        sleep_sec=sleep_sec,
        dry_run=dry_run,
        retry_count=retry_count,
        logger=logger,
    )

    total = 0
    downloaded = 0
    skipped = 0
    failed = 0

    _emit_json_event(
        args.json_output,
        "start",
        mode=args.mode,
        dry_run=dry_run,
        speed=resolved_speed,
        retry_count=retry_count,
        limit=limit or 0,
    )
    active_iter: Iterable[Any]
    pbar = None
    if args.json_output:
        active_iter = iterator
    else:
        pbar = tqdm(iterator, desc=args.mode, unit="illust", total=limit, dynamic_ncols=True)
        active_iter = pbar

    for illust in active_iter:
        total += 1
        illust_id = int(getattr(illust, "id", 0))
        title = getattr(illust, "title", "")[:20]
        did_download = False
        step_status = "skipped"
        try:
            did_download = downloader.download_illust(illust, history)
            if did_download:
                downloaded += 1
                step_status = "downloaded"
                if not dry_run:
                    history = add_downloaded_id(illust_id, history)
            else:
                skipped += 1
                step_status = "skipped"
        except Exception as exc:  # pragma: no cover - integration behavior
            failed += 1
            step_status = "failed"
            error_type = _classify_error(exc)
            logger.error(
                "download_failed illust_id=%s category=%s error=%s",
                illust_id,
                error_type,
                exc,
            )
            _emit_json_event(
                args.json_output,
                "error",
                stage="download",
                category=error_type,
                illust_id=illust_id,
                title=title,
                message=str(exc),
            )
            if pbar is not None:
                pbar.set_postfix_str(f"DL:{downloaded} fail:{failed}")
        else:
            if pbar is not None:
                if did_download:
                    pbar.set_postfix_str(f"DL:{downloaded} skip:{skipped} {title}")
                else:
                    pbar.set_postfix_str(f"DL:{downloaded} skip:{skipped}")
        _emit_json_event(
            args.json_output,
            "progress",
            mode=args.mode,
            processed=total,
            downloaded=downloaded,
            skipped=skipped,
            failed=failed,
            illust_id=illust_id,
            title=title,
            status=step_status,
        )
        if limit is not None and total >= limit:
            break
    if pbar is not None:
        pbar.close()

    _emit_json_event(
        args.json_output,
        "done",
        mode=args.mode,
        total=total,
        downloaded=downloaded,
        skipped=skipped,
        failed=failed,
        dry_run=dry_run,
    )
    if not args.json_output:
        print(tr("cli.done.summary", lang, total, downloaded, skipped, failed))
        if dry_run:
            print(tr("cli.done.dry_run", lang))
    return 0


def _resolve_parser_language(argv: list[str] | None) -> str:
    pre_parser = argparse.ArgumentParser(add_help=False)
    pre_parser.add_argument("--lang")
    known_args, _ = pre_parser.parse_known_args(argv)
    config = load_config()
    return resolve_language(getattr(known_args, "lang", None), config)


def main(argv: list[str] | None = None) -> int:
    parser_lang = _resolve_parser_language(argv)
    parser = build_parser(parser_lang)
    args = parser.parse_args(argv)
    return run(args)
