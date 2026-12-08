"""kids_steps.py -- Steps children can help with (docs/plans/kids.md point 5, wish 26b stage 4).

Ingest-side, deterministic and offline, like ``techniques.py``: the hand-kept word lists in
``kids_steps.json`` decide per stored recipe whether its steps get the tag ``kids``. It is an
allow list, not a block list: a step is tagged only when **every sentence** of it names a safe
action (washing, stirring, mixing, kneading, weighing, sprinkling, spreading, tearing herbs,
...), and only in a recipe that is cold and plain from start to end. One risky word anywhere
keeps the whole recipe untagged: a ``never`` word (knife, grater, blender, raw meat or fish)
or a ``raw`` word (raw meat dishes, raw fish, eggs) in a step or an ingredient line, a
``heat`` word (pan, pot, oven, preheating, boiling, frying, flame, ...) in a step or an
ingredient line, or a duration in a step. A word list cannot tell that "stir the soup" is hot
when the pot went on the stove two steps earlier, or that "1 Zwiebel, gehackt" needed a knife,
so the rule decides per recipe and reads the ingredient lines too. Anything not clearly safe
stays untagged; the runtime only shows the tag and an adult decides what their child does.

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

# Sentences of a step; each one has to name a safe action on its own. Commas and "und" stay
# inside a sentence, so "Joghurt, Haferflocken und Honig verrühren" is one sentence.
_SENTENCES = re.compile(r"[.;:!?]|\b(?:dann|danach|then|luego|después)\b")


def _alternation(patterns: Sequence[str]) -> re.Pattern[str]:
    return re.compile("|".join(f"(?:{p})" for p in patterns))


@cache
def _lists() -> tuple[re.Pattern[str], re.Pattern[str], re.Pattern[str]]:
    data = json.loads(_WORDS.read_text(encoding="utf-8"))
    return (
        _alternation(data["safe"]),
        _alternation(data["never"] + data["raw"] + data["heat"]),
        _alternation(data["duration"]),
    )


def _lower(text: object) -> str | None:
    return text.lower() if isinstance(text, str) and text.strip() else None


def is_risky(step: object) -> bool:
    """Whether a step names a knife, heat, a hot or sharp appliance, raw meat, fish or eggs,
    or a duration; one such step keeps every step of its recipe untagged."""
    lower = _lower(step)
    if lower is None:
        return False
    _, risky, duration = _lists()
    return risky.search(lower) is not None or duration.search(lower) is not None


def is_risky_ingredient(line: object) -> bool:
    """Whether an ingredient line names knife work ("gehackt"), heat, raw meat, fish or eggs.
    A line is its text or a parsed line (``raw`` and ``name`` are read). Durations are not
    checked: ingredient lines carry amounts, not times."""
    if isinstance(line, dict):
        return any(is_risky_ingredient(line.get(key)) for key in ("raw", "name"))
    lower = _lower(line)
    return lower is not None and _lists()[1].search(lower) is not None


def can_help(step: object) -> bool:
    """Whether every sentence of the step names a safe action and nothing in it is risky
    (``tag`` also requires the whole recipe to be free of risky steps and ingredients)."""
    lower = _lower(step)
    if lower is None or is_risky(lower):
        return False
    safe = _lists()[0]
    sentences = [s for s in _SENTENCES.split(lower) if re.search(r"\w", s)]
    return bool(sentences) and all(safe.search(s) is not None for s in sentences)


def tag(steps: Sequence[Any], ingredients: Sequence[Any] = ()) -> list[list[str]]:
    """Tags per step of ``steps``, parallel to them (``["kids"]`` or ``[]``): none at all
    when any step or ingredient line of the recipe is risky."""
    if any(is_risky(step) for step in steps) or any(is_risky_ingredient(i) for i in ingredients):
        return [[] for _ in steps]
    return [[KIDS] if can_help(step) else [] for step in steps]
