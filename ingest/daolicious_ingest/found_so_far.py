"""found_so_far.py -- What a reader has read while it is still reading (ADR 0095).

The readers stream Claude's answer; this writes the names in it to ``found.json`` as they arrive,
and the web app shows them over the photo. They are words from the photo, not a result: nothing is
rated or stored from them, and the reader's own file replaces them.

Contract v1 (``Import/DraftStore.Found.cs``)::

    found.json  {"v": 1, "title": "Linsensuppe", "items": ["200 g Linsen", "1 Zwiebel"]}
"""

from __future__ import annotations

import json
import math
import time
from collections.abc import Callable
from pathlib import Path
from typing import Any

from daolicious_ingest.logs import get_logger
from daolicious_ingest.partial_json import read_so_far

_log = get_logger(__name__)

CONTRACT_VERSION = 1
FILE = "found.json"
MAX_ITEMS = 80
MAX_CHARS = 80

# The page asks about twice a second; writing more often would only wear the disk.
_PAUSE_S = 0.25

Names = Callable[[dict[str, Any]], tuple[str, list[Any]]]


def _clean(value: Any) -> str:  # noqa: ANN401 -- JSON value
    return " ".join(value.split())[:MAX_CHARS].rstrip() if isinstance(value, str) else ""


def finished_parts(text: Any, separator: str) -> list[str]:  # noqa: ANN401 -- JSON value
    """The parts of a text that is still being written, without the last, unfinished one."""
    return text.split(separator)[:-1] if isinstance(text, str) else []


class FoundSoFar:
    """Callback for ``ask_claude``: *names* takes title and items out of the unfinished answer.

    With *cut_texts* it also sees a text that has only begun; otherwise only finished ones.
    """

    def __init__(self, folder: Path, names: Names, *, cut_texts: bool = False) -> None:
        self._folder = folder
        self._names = names
        self._cut_texts = cut_texts
        self._written: dict[str, Any] | None = None
        self._next = 0.0

    def __call__(self, text: str) -> None:
        """Write what *text*, the answer until now, names."""
        now = time.monotonic()
        if now < self._next:
            return
        self._next = now + _PAUSE_S
        try:
            self._show(text)
        except Exception as exc:
            # Only a preview: whatever goes wrong with it, the reading itself goes on.
            _log.warning("Preview left out: %s: %s", type(exc).__name__, exc)
            self._next = math.inf

    def _show(self, text: str) -> None:
        try:
            answer = read_so_far(text, cut_texts=self._cut_texts)
        except ValueError:
            return  # nothing readable yet
        if not isinstance(answer, dict):
            return
        title, items = self._names(answer)
        named = [name for item in items if (name := _clean(item))]
        found = {"v": CONTRACT_VERSION, "title": _clean(title), "items": named[:MAX_ITEMS]}
        if found == self._written or not (found["title"] or named):
            return
        self._written = found
        # Written beside and moved over, so the page never reads half a file.
        beside = self._folder / f"{FILE}.new"
        beside.write_text(json.dumps(found, ensure_ascii=False), encoding="utf-8")
        beside.replace(self._folder / FILE)
