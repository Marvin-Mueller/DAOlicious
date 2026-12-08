"""kids_steps.py -- Steps children can help with (ADR 0045 point 5, wish 26b stage 4).

Ingest-side, deterministic and offline, like ``techniques.py``: the hand-kept word lists in
``kids_steps.json`` decide per stored step whether it gets the tag ``kids``. A step is tagged
only when it names a safe action (washing, stirring, mixing, kneading, weighing, sprinkling,
tearing herbs, cracking eggs, ...) **and** none of the ``never`` words (knife, grater,
blender, heat, pan, pot, oven, boiling, frying, raw meat or fish, ...). When unsure, no tag:
the runtime only shows the tag; an adult decides what their child does.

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


@cache
def _lists() -> tuple[re.Pattern[str], re.Pattern[str]]:
    data = json.loads(_WORDS.read_text(encoding="utf-8"))
    return (
        re.compile("|".join(f"(?:{p})" for p in data["safe"])),
        re.compile("|".join(f"(?:{p})" for p in data["never"])),
    )


def can_help(step: object) -> bool:
    """Whether a child can help with this step: a safe action and nothing on the never list."""
    if not isinstance(step, str) or not step.strip():
        return False
    lower = step.lower()
    safe, never = _lists()
    return safe.search(lower) is not None and never.search(lower) is None


def tag(steps: Sequence[Any]) -> list[list[str]]:
    """Tags per step of ``steps``, parallel to them (``["kids"]`` or ``[]``)."""
    return [[KIDS] if can_help(step) else [] for step in steps]
