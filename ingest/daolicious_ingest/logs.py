"""Diagnostics of the ingest via ``logging``.

stdout stays the line protocol the app reads (``Progress:``, ``Error-Code:``,
``Summary:`` …); everything diagnostic goes through ``logging`` to stderr, which the app
keeps for its own log and error details. One handler on the package logger, so every
module just calls ``get_logger(__name__)``.
"""

from __future__ import annotations

import logging
import sys

_PACKAGE = "daolicious_ingest"
_FORMAT = "[%(module)s] %(levelname)s: %(message)s"


class _CurrentStderrHandler(logging.Handler):
    """Writes to whatever ``sys.stderr`` is at emit time (tests swap it)."""

    def emit(self, record: logging.LogRecord) -> None:
        try:
            sys.stderr.write(self.format(record) + "\n")
        except Exception:
            self.handleError(record)


def get_logger(name: str) -> logging.Logger:
    """Logger below the package logger; sets up the stderr handler once (INFO and up)."""
    package = logging.getLogger(_PACKAGE)
    if not package.handlers:
        handler = _CurrentStderrHandler()
        handler.setFormatter(logging.Formatter(_FORMAT))
        package.addHandler(handler)
        package.setLevel(logging.INFO)
        package.propagate = False
    return logging.getLogger(name if name.startswith(_PACKAGE) else f"{_PACKAGE}.{name}")
