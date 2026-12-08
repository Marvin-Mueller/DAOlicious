"""basics.py -- Lines usually at home (docs/features/budget.md): salt, pepper, oil, water, vinegar,
sugar, flour, dried herbs and spices.

Ingest-side, deterministic and offline, like the store department (``departments.py``): the
line's canonical name (or its raw text) is matched against the hand-kept vocabulary in
``basics.json``. ``departments.annotate`` stamps ``basic: true`` on such lines; the runtime
only reads the stamp (shopping cost of a recipe or week leaves them out) and never matches
names itself. A line that names a fresh marker ("1 Bund Thymian", "frischer Rosmarin") is
bought for the dish and is no basic. Substitutes are never basics: they are bought on purpose.
"""

from __future__ import annotations

import json
from dataclasses import dataclass
from functools import cache
from pathlib import Path
from typing import Any

from daolicious_ingest.departments import normalize, word_matches

_VOCABULARY = Path(__file__).with_name("basics.json")


@dataclass(frozen=True)
class _Vocabulary:
    stems: tuple[str, ...]
    words: frozenset[str]
    fresh: frozenset[str]
    fresh_suffixes: tuple[str, ...]
    ground: frozenset[str]
    special: tuple[str, ...]
    separators: frozenset[str]
    pepper_vegetable: frozenset[str]


@cache
def _vocabulary() -> _Vocabulary:
    data = json.loads(_VOCABULARY.read_text(encoding="utf-8"))
    return _Vocabulary(
        stems=tuple(data["stems"]),
        words=frozenset(data["words"]),
        fresh=frozenset(data["fresh_markers"]),
        fresh_suffixes=tuple(data["fresh_suffixes"]),
        ground=frozenset(data["ground_words"]),
        special=tuple(data["special"]),
        separators=frozenset(data["item_separators"]),
        pepper_vegetable=frozenset(data["pepper_vegetable"]),
    )


def _names_fresh(tokens: list[str], vocab: _Vocabulary) -> bool:
    """A fresh marker ("Bund", "Rosmarinzweig"), unless "frisch" only says "frisch gemahlen"."""
    for i, token in enumerate(tokens):
        if token in vocab.fresh:
            if token.startswith("frisch") and i + 1 < len(tokens) and tokens[i + 1] in vocab.ground:
                continue
            return True
        if token.endswith(vocab.fresh_suffixes):
            return True
    return False


def _item_part(text: str, vocab: _Vocabulary) -> list[str]:
    """Words of the item a line names: before a comma or a joining word ("mit", "in").

    Used for the canonical name and the raw text alike: "Thunfisch in Öl" is tuna,
    "Lachs mit Salz und Pfeffer" salmon, "red pepper, diced" a red pepper.
    """
    tokens = normalize(text.split(",", 1)[0]).split()
    for i, token in enumerate(tokens):
        if i > 0 and token in vocab.separators:
            return tokens[:i]
    return tokens


def _names_pepper_vegetable(tokens: list[str], vocab: _Vocabulary) -> bool:
    """English "pepper" after a colour or chili word is a vegetable ("red pepper",
    "jalapeño pepper"), not the spice; "black pepper" or "cayenne pepper" stay basics."""
    return any(
        token in ("pepper", "peppers") and i > 0 and tokens[i - 1] in vocab.pepper_vegetable
        for i, token in enumerate(tokens)
    )


def _matches(tokens: list[str], vocab: _Vocabulary) -> bool:
    if not tokens or any(token.startswith(vocab.special) for token in tokens):
        return False
    if _names_pepper_vegetable(tokens, vocab):
        return False
    padded = f" {' '.join(tokens)} "
    for stem in vocab.stems:
        if " " in stem:
            if f" {stem} " in padded:
                return True
        elif any(word_matches(token, stem) for token in tokens):
            return True
    return any(token in vocab.words for token in tokens)


def is_basic(name: str | None, raw: str | None = None) -> bool:
    """True when ``name`` (else the item part of ``raw``) is a basic and ``raw`` is not fresh.

    The canonical name decides when there is one; the raw text is only the fallback. Either
    way only the item it names counts ("Lachs mit Salz" is salmon, "Zucchini, in Öl
    angebraten" zucchini), because the parser keeps such tails in the canonical name.
    """
    vocab = _vocabulary()
    if _names_fresh(normalize(raw or "").split(), vocab):
        return False
    if name and normalize(name).split():
        return _matches(_item_part(name, vocab), vocab)
    return _matches(_item_part(raw or "", vocab), vocab)


def annotate_line(line: dict[str, Any]) -> None:
    """Set ``basic`` on one ingredient line (in place, idempotent)."""
    line["basic"] = is_basic(line.get("canonical_name"), line.get("raw"))
