"""step_sentences.py -- The recipe steps as lowercased sentences.

Cooking context, heat state and split point all judge a food sentence by sentence, so they must
split the steps alike.

Pure functions, no I/O.
"""

from __future__ import annotations

import re
from collections.abc import Sequence

_SENTENCE_SPLIT = re.compile(r"[.!?;\n]+")


def sentences_of(step: str) -> list[str]:
    """The sentences of one step, lowercased, without empty ones."""
    return [s.strip() for s in _SENTENCE_SPLIT.split(step.lower()) if s.strip()]


def all_sentences(instructions: Sequence[str]) -> list[str]:
    """The sentences of all steps in order."""
    return [s for step in instructions or () if step for s in sentences_of(step)]
