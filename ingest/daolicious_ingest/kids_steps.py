"""kids_steps.py -- Steps children can help with (ADR 0045 point 5, wish 26b stage 4).

Ingest-side, deterministic and offline, like ``techniques.py``: the hand-kept word lists in
``kids_steps.json`` decide per stored recipe whether its steps get the tag ``kids``. Only a
recipe that needs no heat, no knife and no hot or sharp appliance at all gets tags: if any
step names a ``never`` word (knife, grater, blender, raw meat or fish, ...), a ``heat`` word
(pan, pot, oven, preheating, boiling, frying, flame, ...) or a duration ("10 Minuten",
"for 5 minutes"), no step of the recipe is tagged. A word list cannot tell that "stir the
soup" is hot when the pot went on the stove two steps earlier, so the rule decides per
recipe. In a cold recipe, a step is tagged when it names a safe action (washing, stirring,
mixing, kneading, weighing, sprinkling, tearing herbs, cracking eggs, ...). When unsure, no
tag: the runtime only shows the tag; an adult decides what their child does.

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
def _lists() -> tuple[re.Pattern[str], re.Pattern[str]]:
    data = json.loads(_WORDS.read_text(encoding="utf-8"))
    return (
        _alternation(data["safe"]),
        _alternation(data["never"] + data["heat"] + data["duration"]),
    )


def _lower(step: object) -> str | None:
    return step.lower() if isinstance(step, str) and step.strip() else None


def is_risky(step: object) -> bool:
    """Whether the step names a knife, heat, a hot or sharp appliance, raw meat or fish, or a
    duration; one such step keeps every step of its recipe untagged."""
    lower = _lower(step)
    return lower is not None and _lists()[1].search(lower) is not None


def can_help(step: object) -> bool:
    """Whether a child can help with this step on its own: a safe action and nothing risky
    (``tag`` also requires the whole recipe to be free of risky steps)."""
    lower = _lower(step)
    return lower is not None and _lists()[0].search(lower) is not None and not is_risky(lower)


def tag(steps: Sequence[Any]) -> list[list[str]]:
    """Tags per step of ``steps``, parallel to them (``["kids"]`` or ``[]``): none at all
    when any step of the recipe is risky."""
    if any(is_risky(step) for step in steps):
        return [[] for _ in steps]
    return [[KIDS] if can_help(step) else [] for step in steps]
