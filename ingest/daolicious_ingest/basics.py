"""basics.py -- Lines usually at home (ADR 0044): salt, pepper, oil, water, vinegar, sugar,
flour, dried herbs and spices.

Ingest-side, deterministic and offline, like the store department (``departments.py``): the
line's canonical name (or its raw text) is matched against the hand-kept vocabulary in
``basics.json``. ``departments.annotate`` stamps ``basic: true`` on such lines; the runtime
only reads the stamp (shopping cost of a recipe or week leaves them out) and never matches
names itself. A line that names a fresh marker ("1 Bund Thymian", "frischer Rosmarin") is
bought for the dish and is no basic. Substitutes are never basics: they are bought on purpose.
"""

from __future__ import annotations

import json
from functools import cache
from pathlib import Path
from typing import Any

from daolicious_ingest.departments import normalize, word_matches

_VOCABULARY = Path(__file__).with_name("basics.json")


@cache
def _vocabulary() -> tuple[tuple[str, ...], frozenset[str], frozenset[str]]:
    data = json.loads(_VOCABULARY.read_text(encoding="utf-8"))
    return (
        tuple(data["stems"]),
        frozenset(data["words"]),
        frozenset(data["fresh_markers"]),
    )


def is_basic(name: str | None, raw: str | None = None) -> bool:
    """True when ``name`` (else ``raw``) is a basic and ``raw`` names no fresh marker."""
    stems, words, fresh = _vocabulary()
    raw_words = set(normalize(raw or "").split())
    if raw_words & fresh:
        return False
    for text in (name, raw):
        tokens = normalize(text or "").split()
        if not tokens:
            continue
        padded = f" {' '.join(tokens)} "
        for stem in stems:
            if " " in stem:
                if f" {stem} " in padded:
                    return True
            elif any(word_matches(token, stem) for token in tokens):
                return True
        if any(token in words for token in tokens):
            return True
        if name:
            # The canonical name decides when there is one; the raw text is only the fallback.
            return False
    return False


def annotate_line(line: dict[str, Any]) -> None:
    """Set ``basic`` on one ingredient line (in place, idempotent)."""
    line["basic"] = is_basic(line.get("canonical_name"), line.get("raw"))
