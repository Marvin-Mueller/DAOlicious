"""tastes.py -- Taste tags per ingredient line (docs/features/kids.md point 4): ``hot`` for lines
that make a dish hot (chili, cayenne, sambal, harissa, sriracha and other hot sauces, wasabi,
horseradish, hot curry paste, jalapeño).

Ingest-side, deterministic and offline, like ``basic`` (``basics.py``): the line's canonical
name (else its raw text) is matched against the hand-kept vocabulary in ``tastes.json``.
``departments.annotate`` stamps ``tastes: ["hot"]`` on such lines; the runtime only reads the
stamp ("Mag es mild" per person) and never matches names itself. A taste never changes the
traffic light.
"""

from __future__ import annotations

import json
from dataclasses import dataclass
from functools import cache
from pathlib import Path
from typing import Any

from daolicious_ingest.departments import normalize, word_matches

_VOCABULARY = Path(__file__).with_name("tastes.json")

HOT = "hot"


@dataclass(frozen=True)
class _Words:
    prefixes: tuple[str, ...]
    stems: tuple[str, ...]
    phrases: tuple[str, ...]
    excluded: tuple[str, ...]


@cache
def _hot() -> _Words:
    data = json.loads(_VOCABULARY.read_text(encoding="utf-8"))["hot"]
    return _Words(
        prefixes=tuple(data["prefixes"]),
        stems=tuple(data["stems"]),
        phrases=tuple(normalize(p) for p in data["phrases"]),
        excluded=tuple(data["not"]),
    )


def is_hot(name: str | None, raw: str | None = None) -> bool:
    """True when the canonical name or the raw text names something that makes a dish hot.

    The raw text counts too, because the parser may drop "scharf" from "Paprikapulver, scharf".
    """
    return _names_hot(normalize(name or "")) or _names_hot(normalize(raw or ""))


def _names_hot(text: str) -> bool:
    tokens = text.split()
    if not tokens:
        return False
    words = _hot()
    tokens = [t for t in tokens if not t.startswith(words.excluded)]
    padded = f" {' '.join(tokens)} "
    if any(f" {phrase} " in padded for phrase in words.phrases):
        return True
    return any(
        token.startswith(words.prefixes) or any(word_matches(token, stem) for stem in words.stems)
        for token in tokens
    )


def annotate_line(line: dict[str, Any]) -> None:
    """Set ``tastes`` on one ingredient line (in place, idempotent); no key when it has none."""
    if is_hot(line.get("canonical_name"), line.get("raw")):
        line["tastes"] = [HOT]
    else:
        line.pop("tastes", None)
