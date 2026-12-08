"""kids_steps.py -- Steps children can help with (ADR 0045 point 5, wish 26b stage 4).

Ingest-side, deterministic and offline, like ``techniques.py``: the hand-kept word lists in
``kids_steps.json`` decide per stored step whether it gets the tag ``kids``. A step is tagged
only when it names a safe action (washing, stirring, mixing, kneading, weighing, sprinkling,
tearing herbs, cracking eggs, ...) **and** none of the ``never`` words (knife, grater,
blender, raw meat or fish, ...), ``heat`` words (pan, pot, oven, boiling, frying, flame, ...)
or durations ("10 Minuten", "for 5 minutes"). On top, ``tag`` stops tagging for good at the
first step that names heat or a duration: once the pot is on the stove, a later "stir the
soup" is hot without saying so. Only preheating the oven does not count as going onto the
heat. When unsure, no tag: the runtime only shows the tag; an adult decides what their child
does.

The result is stored as ``step_tags_json`` on the recipe row, one list per step, parallel to
``instructions_json``::

    [["kids"], [], ["kids"]]

Pure, no I/O beyond reading the word lists once, no LLM.
"""

from __future__ import annotations

import json
import re
from collections.abc import Sequence
from functools import cache
from pathlib import Path
from typing import Any

_WORDS = Path(__file__).with_name("kids_steps.json")

KIDS = "kids"


def _alternation(patterns: Sequence[str]) -> re.Pattern[str]:
    return re.compile("|".join(f"(?:{p})" for p in patterns))


@cache
def _lists() -> tuple[re.Pattern[str], re.Pattern[str], re.Pattern[str], re.Pattern[str]]:
    data = json.loads(_WORDS.read_text(encoding="utf-8"))
    return (
        _alternation(data["safe"]),
        _alternation(data["never"]),
        _alternation(data["heat"] + data["duration"]),
        _alternation(data["preheat"]),
    )


def _lower(step: object) -> str | None:
    return step.lower() if isinstance(step, str) and step.strip() else None


def can_help(step: object) -> bool:
    """Whether a child can help with this step on its own: a safe action, nothing on the
    never or heat lists and no duration (``tag`` also looks at the steps before)."""
    lower = _lower(step)
    if lower is None:
        return False
    safe, never, hot, _ = _lists()
    return (
        safe.search(lower) is not None and never.search(lower) is None and hot.search(lower) is None
    )


_CLAUSES = re.compile(r"[.,;:!?]|\b(?:und|dann|and|then|y|luego)\b")


def starts_heat(step: object) -> bool:
    """Whether the recipe goes onto the heat in this step (heat word or duration), so no
    later step can be tagged. A clause that only preheats the oven does not count; the
    other clauses of the step still do."""
    lower = _lower(step)
    if lower is None:
        return False
    _, _, hot, preheat = _lists()
    return any(
        hot.search(clause) is not None and preheat.search(clause) is None
        for clause in _CLAUSES.split(lower)
    )


def tag(steps: Sequence[Any]) -> list[list[str]]:
    """Tags per step of ``steps``, parallel to them (``["kids"]`` or ``[]``): only steps
    before the first one that goes onto the heat can be tagged."""
    tags: list[list[str]] = []
    hot = False
    for step in steps:
        tags.append([KIDS] if not hot and can_help(step) else [])
        hot = hot or starts_heat(step)
    return tags
