"""partial_json.py -- Reads a JSON answer that is still being written.

Only what is certain counts: a value is taken once the comma or bracket behind it is there.
"""

from __future__ import annotations

import json
import re
from typing import Any

# A text ends at its quote or, still being written, before an escape that is not whole yet.
_TOKEN = re.compile(
    r'"(?:[^"\\]'
    r"|\\[^u]"
    r"|\\u(?![dD][89abAB])[0-9a-fA-F]{4}"
    r"|\\u[dD][89abAB][0-9a-fA-F]{2}\\u[0-9a-fA-F]{4}"
    r')*(?P<end>"?)'
    r"|[\[\]{}:,]"
)
_CLOSING = {"[": "]", "{": "}"}


def read_so_far(text: str, *, cut_texts: bool = False) -> Any:  # noqa: ANN401 -- JSON value
    """The finished part of *text*, with *cut_texts* also a text that has only begun.

    Raises ``ValueError`` where there is nothing to read yet, or no JSON.
    """
    open_ends: list[str] = []
    finished = ""
    before = ""
    for token in _TOKEN.finditer(text):
        mark = token[0][0]
        if mark == '"' and not token["end"]:
            is_value = before in (":", "[") or (before == "," and open_ends[-1:] == ["]"])
            if cut_texts and is_value:
                finished = text[: token.end()] + '"' + "".join(reversed(open_ends))
            break
        if mark in _CLOSING:
            open_ends.append(_CLOSING[mark])
        elif mark in "]}" and open_ends:
            open_ends.pop()
        if mark in "[]{}":
            finished = text[: token.end()] + "".join(reversed(open_ends))
        elif mark == ",":
            finished = text[: token.start()] + "".join(reversed(open_ends))
        before = mark
    return json.loads(finished)
