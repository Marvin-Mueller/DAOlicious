"""techniques.py -- Kitchen techniques in the stored German steps (docs/features/techniques.md,
wish 34b).

Ingest-side, deterministic and offline, like the structural role and the cooking context:
the hand-kept vocabulary ``techniques.json`` (technique id, German patterns, ``unless``
patterns) is matched against each step. The result is stored as ``techniques_json`` on the
recipe row and on each written variant::

    [{"step": 2, "at": 41, "id": "sweat"}]

``step`` is the 0-based index into ``instructions_json``, ``at`` the character offset of
the match in the German step, ``id`` the technique. At most one entry per technique and
step and at most three per step (the first three in text order). The runtime only maps the
ids to how-to articles and places them on a step's screen; it never matches words itself.

Precision beats recall: a missed tag costs nothing, a wrong tag shows a how-to that does not
fit. An ``unless`` pattern in the same sentence as the match rules it out ("Tee 5 Minuten
ziehen lassen" is no poaching). A pattern may also name ``needs`` words, one of which must be
in the same sentence ("ziehen lassen" is poaching only next to "wasser", "brühe", ...; a
sauce or spices in oil "ziehen lassen" are not).

Pure, no I/O beyond reading the vocabulary once, no LLM.
"""

from __future__ import annotations

import json
import re
from collections.abc import Sequence
from dataclasses import dataclass
from functools import cache
from pathlib import Path
from typing import Any

_VOCABULARY = Path(__file__).with_name("techniques.json")

MAX_PER_STEP = 3

# A sentence ends at ". ", "! ", "? " or ";" (abbreviations like "ca." rarely matter here:
# a too short sentence only lets an ``unless`` word count less, never adds a tag).
_SENTENCE_END = re.compile(r"[.!?;](?:\s|$)")


@dataclass(frozen=True)
class _Pattern:
    regex: re.Pattern[str]
    needs: tuple[re.Pattern[str], ...]


@dataclass(frozen=True)
class _Technique:
    id: str
    patterns: tuple[_Pattern, ...]
    unless: tuple[re.Pattern[str], ...]


def _word(pattern: str) -> re.Pattern[str]:
    return re.compile(r"(?<![\w])(?:" + pattern + r")(?![\w])")


def _pattern(entry: str | dict[str, Any]) -> _Pattern:
    if isinstance(entry, str):
        return _Pattern(_word(entry), ())
    # A needs word may end a compound ("salzwasser", "gemüsebrühe"), so no leading boundary.
    needs = tuple(re.compile(r"(?:" + n + r")(?![\w])") for n in entry["needs"])
    return _Pattern(_word(entry["pattern"]), needs)


@cache
def _vocabulary() -> tuple[_Technique, ...]:
    data = json.loads(_VOCABULARY.read_text(encoding="utf-8"))
    return tuple(
        _Technique(
            id=entry["id"],
            patterns=tuple(_pattern(p) for p in entry["patterns"]),
            unless=tuple(_word(p) for p in entry.get("unless", [])),
        )
        for entry in data["techniques"]
    )


def known_ids() -> list[str]:
    """Every technique id of the vocabulary, in file order."""
    return [t.id for t in _vocabulary()]


def _sentence(text: str, at: int) -> str:
    start = 0
    for end in _SENTENCE_END.finditer(text):
        if end.end() > at:
            return text[start : end.end()]
        start = end.end()
    return text[start:]


def _first_match(technique: _Technique, step: str) -> int | None:
    hits = sorted((m.start(), p.needs) for p in technique.patterns for m in p.regex.finditer(step))
    for at, needs in hits:
        sentence = _sentence(step, at)
        if any(u.search(sentence) for u in technique.unless):
            continue
        if not needs or any(n.search(sentence) for n in needs):
            return at
    return None


def tag(steps: Sequence[Any]) -> list[dict[str, Any]]:
    """Techniques per step of the stored German ``steps``, in step and text order."""
    tags: list[dict[str, Any]] = []
    for index, raw in enumerate(steps):
        if not isinstance(raw, str) or not raw.strip():
            continue
        lower = raw.lower()
        found = [
            (at, technique.id)
            for technique in _vocabulary()
            if (at := _first_match(technique, lower)) is not None
        ]
        found.sort()
        tags.extend({"step": index, "at": at, "id": tid} for at, tid in found[:MAX_PER_STEP])
    return tags
