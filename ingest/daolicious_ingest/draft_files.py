"""draft_files.py -- What the readers of a draft folder share: contract files, texts, clean-up."""

from __future__ import annotations

import json
from collections.abc import Iterable
from pathlib import Path
from typing import Any

from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)


def read_contract(path: Path, version: int = 1) -> dict[str, Any]:
    """A contract file as an object, ``{}`` when missing, broken or of another version."""
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return {}
    return data if isinstance(data, dict) and data.get("v") == version else {}


def one_line(value: Any) -> str:  # noqa: ANN401 -- JSON value
    """A text with single spaces, empty for anything that is none."""
    return " ".join(value.split()) if isinstance(value, str) else ""


def delete_files(paths: Iterable[Path]) -> None:
    """Delete photos once read; the web app deletes the inputs again after the job."""
    for path in paths:
        try:
            path.unlink()
        except OSError as exc:
            _log.warning("Photo not deleted: %s", exc)
