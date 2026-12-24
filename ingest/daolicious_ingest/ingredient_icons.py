"""ingredient_icons.py -- Small drawn icon per ingredient line (docs/features/ingredient-icons.md).

Ingest-side, deterministic and offline, like the store department (``departments.py``): the
line's canonical name, else the head of its raw text, is matched against the hand-kept
vocabulary in ``ingredient_icons.json`` with the department matcher's stem rules (head of a
German compound decides, longest stem wins). The head is the raw line up to its first comma,
bracket or joining word, so a preparation note ("in kaltem Wasser eingeweicht") never picks the
icon. A generic canonical name ("Nüsse (allgemein)") is skipped when there is a raw line, so the
line's own word decides. A stem under ``none`` wins like any other but gives no icon, so
"Tomatenmark" never shows a tomato and "Erdnussbutter" never a butter block.

``departments.annotate`` stamps ``icon`` (an id of the sprite ``wwwroot/img/ingredients.svg``)
on every line and every substitute that has one; the runtime only reads the id.
"""

from __future__ import annotations

import json
import re
from functools import cache
from pathlib import Path
from typing import Any

from daolicious_ingest.departments import (
    content_words,
    normalize,
    shelf_name,
    stem_in,
    without_purpose,
)

_VOCABULARY = Path(__file__).with_name("ingredient_icons.json")
#: Marks a ``none`` stem in the stem table: known, but no icon.
_NONE = ""
#: Where the ingredient part of a raw line ends: a comma, a bracket or a joining word that
#: starts a second ingredient or a preparation note ("Zimt und Zucker", "für 500 ml Wasser").
_HEAD_END = re.compile(
    r"[,;(\[/:]|\s(?:und|oder|mit|ohne|für|fuer|zum|zur|in|im|auf|aus|nach|als|bzw)\s",
    re.IGNORECASE,
)
#: Spoon and pinch units: "1 TL Paprika" is the spice, not the vegetable.
_SPICE_UNITS = frozenset(
    {"tl", "el", "msp", "prise", "prisen", "teeloeffel", "essloeffel", "messerspitze"}
)

#: Cuts that fish and meat share: the animal in front picks the icon ("Störsteak").
_CUT = re.compile(r"(?<=[a-z]{3})(?:(?:filet|steak|loin|ruecken|baeckchen)s?)+$")
_FISH_ICONS = frozenset({"fish", "salmon"})


@cache
def _stems() -> tuple[tuple[str, str], ...]:
    """(stem, icon id) pairs, longest stem first; ``none`` stems carry an empty id."""
    data = json.loads(_VOCABULARY.read_text(encoding="utf-8"))
    pairs = [(stem, icon) for icon, stems in data["icons"].items() for stem in stems]
    pairs += [(stem, _NONE) for stem in data["none"]]
    seen: set[str] = set()
    for stem, _ in pairs:
        if stem in seen:
            raise ValueError(f"ingredient_icons.json: stem '{stem}' is listed twice")
        seen.add(stem)
    return tuple(sorted(pairs, key=lambda pair: -len(pair[0])))


def icon_ids() -> frozenset[str]:
    """Every icon id of the vocabulary (each needs a symbol in the sprite)."""
    return frozenset(icon for _, icon in _stems() if icon != _NONE)


def _match(name: str | None) -> str | None:
    """The longest matching stem's id (``""`` for a ``none`` stem); None when nothing matches.
    What a food is for ("Butter für Plätzchen") counts only when nothing in front matches."""
    food = _match_words(content_words(without_purpose(name)))
    return _match_words(content_words(name)) if food is None else food


def _match_words(words: list[str]) -> str | None:
    if not words:
        return None
    animal = _longest([_CUT.sub("", word) for word in words])
    return animal if animal in _FISH_ICONS else _longest(words)


def _longest(words: list[str]) -> str | None:
    return next((icon for stem, icon in _stems() if stem_in(words, stem)), None)


def _head(raw: str | None) -> str | None:
    """The ingredient part of a raw line: up to its first comma, bracket or joining word."""
    if not raw:
        return None
    return _HEAD_END.split(f" {raw} ", maxsplit=1)[0].strip() or None


def _is_generic(name: str | None) -> bool:
    return "allgemein" in normalize(name or "").split(" ")


def icon_of(name: str | None, raw: str | None = None) -> str | None:
    """Icon id for a line: its canonical ``name`` decides, else the head of its ``raw`` text
    (a generic name gives way to the raw head); None = no icon."""
    head = _head(raw)
    if _is_generic(name) and head:
        icon = _match(head)
    else:
        icon = _match(name)
        if icon is None:
            icon = _match(head)
    if icon == "bell-pepper" and _SPICE_UNITS.intersection(normalize(head or "").split(" ")):
        return None  # "1 TL Paprika" is the spice
    return icon or None


def _stamp(target: dict[str, Any], icon: str | None) -> None:
    if icon:
        target["icon"] = icon
    else:
        target.pop("icon", None)


def annotate_line(line: dict[str, Any]) -> None:
    """Set ``icon`` on one ingredient line (in place, idempotent); no key when it has none."""
    _stamp(line, icon_of(line.get("canonical_name"), line.get("raw")))


def annotate_substitution(substitution: dict[str, Any]) -> None:
    """Set the substitute's own ``icon`` from what it is on the shelf ("Kokosmilch": can)."""
    _stamp(substitution, icon_of(shelf_name(substitution)))
