"""ingredient_icons.py -- Small drawn icon per ingredient line (docs/plans/ingredient-icons.md).

Ingest-side, deterministic and offline, like the store department (``departments.py``): the
line's canonical name, else its raw text, is matched against the hand-kept vocabulary in
``ingredient_icons.json`` with the department matcher's stem rules (head of a German compound
decides, longest stem wins). A stem under ``none`` wins like any other but gives no icon, so
"Tomatenmark" never shows a tomato and "Erdnussbutter" never a butter block.

``departments.annotate`` stamps ``icon`` (an id of the sprite ``wwwroot/img/ingredients.svg``)
on every line and every substitute that has one; the runtime only reads the id.
"""

from __future__ import annotations

import json
from functools import cache
from pathlib import Path
from typing import Any

from daolicious_ingest.departments import content_words, stem_in

_VOCABULARY = Path(__file__).with_name("ingredient_icons.json")
#: Marks a ``none`` stem in the stem table: known, but no icon.
_NONE = ""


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
    """The longest matching stem's id (``""`` for a ``none`` stem); None when nothing matches."""
    words = content_words(name)
    if not words:
        return None
    return next((icon for stem, icon in _stems() if stem_in(words, stem)), None)


def icon_of(name: str | None, raw: str | None = None) -> str | None:
    """Icon id for a line: its canonical ``name`` decides, else its ``raw`` text; None = no icon."""
    icon = _match(name)
    if icon is None:
        icon = _match(raw)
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
    """Set the substitute's own ``icon`` from its shown name ("Kokosmilch": can)."""
    _stamp(substitution, icon_of(substitution.get("to_display")))
