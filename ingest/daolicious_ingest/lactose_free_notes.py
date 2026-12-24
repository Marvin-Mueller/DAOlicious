"""What a line says of one food's lactose: "Rahm (laktosefrei)", "Milch, vegan".

The joined name is rated food by food, so the note must stay with the food it is said of.
"""

from __future__ import annotations

import re
from collections.abc import Callable

# These take the lactose out of the one food they are said of (qualifiers in traits.json), and
# the joined name is rated food by food, so they must stand in the name of that food.
_LACTOSE_FREE = r"(?P<free>la[kc]tosefrei|vegan|pflanzlich)(?:e[mnrs]?)?"
_LACTOSE_FREE_BRACKET_RE = re.compile(rf"\s*\(\s*{_LACTOSE_FREE}\s*\)", re.IGNORECASE)
# The same said between commas, also in front of a choice ("Milch, laktosefrei oder Haferdrink").
LACTOSE_FREE_PART_RE = re.compile(
    rf"\s*[,;]\s*{_LACTOSE_FREE}(?=\s*(?:[,;]|$)|\s+(?:oder|bzw\.?)\s)", re.IGNORECASE
)
# In front of "und" the comma stays, a second food follows: "Milch, laktosefrei und Parmesan".
LACTOSE_FREE_RE = re.compile(_LACTOSE_FREE, re.IGNORECASE)
_CHOICE_RE = re.compile(r"\b(?:oder|bzw|od)\b|/", re.IGNORECASE)
# How such a note is carried behind its food until the foods are told apart: no comma, which would
# make a list of a line that has none, and no round bracket, which the parser drops.
MARK = r" [\g<free>]"
MARK_RE = re.compile(r"\s*\[(la[kc]tosefrei|vegan|pflanzlich)\]", re.IGNORECASE)
_LACTOSE_FREE_FOOD_RE = re.compile(rf"{_LACTOSE_FREE}\s+(?P<food>.+)")


def lactose_free_food(text: str) -> str:
    """ "Milch (laktosefrei)" as "laktosefrei Milch", where a joined line looks its foods up.

    A choice stays: in "Rahm oder Milch (laktosefrei)" only one of the two may be lactose-free.
    """
    said = _LACTOSE_FREE_BRACKET_RE.search(text)
    if not said or _CHOICE_RE.search(text):
        return text
    return f"{said['free'].lower()} {_LACTOSE_FREE_BRACKET_RE.sub('', text).strip()}"


def is_lactose_free_note(part: str) -> bool:
    return LACTOSE_FREE_RE.fullmatch(part.strip()) is not None


def mark_lactose_free(text: str) -> str:
    """ "Rahm (laktosefrei), Zucker" with the note marked, before brackets are dropped."""
    return _LACTOSE_FREE_BRACKET_RE.sub(MARK, text)


def note_lactose_free(notes: dict[int, str], food: int, said: list[str]) -> None:
    """Keep what is said of *food*: "vegan" and "pflanzlich" name another food, so they win."""
    words = [w.lower() for w in ([notes[food]] if food in notes else []) + said]
    notes[food] = next((w for w in words if not w.endswith("tosefrei")), words[0])


def with_note(names: list[str], lactose_free: str | None) -> list[str]:
    """The names with what the line says of their food; for a choice it is open which is meant."""
    if lactose_free is None or len(names) != 1:
        return names
    return [f"{lactose_free} {names[0]}"]


def is_lactose_free_kind(name: str, front: str, name_of: Callable[[str], str]) -> bool:
    """ "Milch, laktosefreie Milch": the second piece only says which milk it is."""
    kind = _LACTOSE_FREE_FOOD_RE.fullmatch(name)
    return kind is not None and name_of(kind["food"]) == front
