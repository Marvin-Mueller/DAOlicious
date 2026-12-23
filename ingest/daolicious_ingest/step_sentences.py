"""The sentences of the cooking steps, as the cooking context and the heat state read them."""

from __future__ import annotations

import re
from collections.abc import Sequence

from daolicious_ingest.suspended_compounds import write_out

_SENTENCE_SPLIT = re.compile(r"[.!?;\n]+")


def sentences_of(instructions: Sequence[str]) -> list[str]:
    """All sentences, lowercase, with "Hasel- und Walnüsse" in full like the name of the line."""
    result: list[str] = []
    for step in instructions or ():
        if not step:
            continue
        text = write_out(step).lower()
        result.extend(s.strip() for s in _SENTENCE_SPLIT.split(text) if s.strip())
    return result
