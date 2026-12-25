"""warm_reader.py -- A reader process that is ready before the photo is (ADR 0095).

Starting Python and loading the Claude client takes the small server two to three seconds, about as
long as the reading itself, and a scan needs it twice: to sort the photo and to read it. The web app
therefore starts this process when the camera opens, gives it one folder after the other and ends it
soon after (``Import/WarmReader.cs``).

Protocol, one line each::

    stdin   {"reader": "draft", "dir": "<draft folder>"}     ("draft" or "menu")
    stdout  what the reader itself prints, then  Exit: <code>

It ends when stdin closes, so it never outlives the web app.
"""

from __future__ import annotations

import json
import sys
import traceback
from collections.abc import Callable, Iterable

from daolicious_ingest import extract_draft, menu_photo
from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

_READERS: dict[str, Callable[[list[str]], int]] = {
    "draft": extract_draft.main,
    "menu": menu_photo.main,
}


def load() -> None:
    """Import what every photo needs, so the first one does not wait for it."""
    import anthropic  # noqa: F401, PLC0415 -- loaded for its side effect
    from PIL import Image  # noqa: PLC0415

    from daolicious_ingest import recognise  # noqa: F401, PLC0415

    Image.init()


def serve(lines: Iterable[str]) -> None:
    """Read one folder per line until there are no more."""
    for line in lines:
        code = 1
        try:
            job = json.loads(line)
            code = _READERS[job["reader"]](["--dir", job["dir"]])
        except Exception:
            _log.error("%s", traceback.format_exc())
        print(f"Exit: {code}", flush=True)


if __name__ == "__main__":
    load()
    serve(sys.stdin)
