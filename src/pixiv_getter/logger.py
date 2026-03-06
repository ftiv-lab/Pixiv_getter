from __future__ import annotations

import logging
from logging.handlers import RotatingFileHandler
from pathlib import Path

from .config import LOG_FILE


class SensitiveDataFilter(logging.Filter):
    def filter(self, record: logging.LogRecord) -> bool:
        message = record.getMessage()
        redacted = message
        for marker in ("refresh_token=", "token="):
            if marker not in redacted:
                continue
            _, _, tail = redacted.partition(marker)
            value = tail.split()[0] if tail else ""
            if not value:
                continue
            if len(value) > 8:
                masked = f"{value[:4]}...{value[-4:]}"
            else:
                masked = "***"
            redacted = redacted.replace(value, masked, 1)
        if redacted != message:
            record.msg = redacted
            record.args = ()
        return True


def build_logger(
    name: str = "pixiv_getter",
    logfile: Path = LOG_FILE,
    *,
    console_enabled: bool = True,
) -> logging.Logger:
    logger = logging.getLogger(name)
    logfile.parent.mkdir(parents=True, exist_ok=True)
    logger.setLevel(logging.INFO)
    logger.propagate = False

    for handler in list(logger.handlers):
        logger.removeHandler(handler)
        handler.close()

    formatter = logging.Formatter("%(asctime)s [%(levelname)s] %(message)s")
    data_filter = SensitiveDataFilter()

    if console_enabled:
        stream_handler = logging.StreamHandler()
        stream_handler.setFormatter(formatter)
        stream_handler.addFilter(data_filter)
        logger.addHandler(stream_handler)

    file_handler = RotatingFileHandler(
        logfile,
        maxBytes=1_000_000,
        backupCount=3,
        encoding="utf-8",
    )
    file_handler.setFormatter(formatter)
    file_handler.addFilter(data_filter)

    logger.addHandler(file_handler)
    return logger
