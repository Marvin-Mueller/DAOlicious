"""The food behind "oder" ("oder 1 Dose Kichererbsen aus dem Glas"), told apart from a mere note."""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.either_or import NOT_A_FOOD, named_foods, names_one_food

_CAPITAL_RE = re.compile(r"[A-ZÄÖÜ]")
_INNER_BRACKET_RE = re.compile(r"\s*\([^()]*\)")
_ARTICLE_RE = re.compile(r"ein(?:e[mnrs]?)?\s+(?=\S)", re.IGNORECASE)
# Where the words about the food begin: "Kichererbsen | aus der Dose", "Schokolade | mit Nüssen".
_BEHIND_FOOD_RE = re.compile(r"\s+(?=(?:aus|in|im|mit|vom|von|nach|ohne|am)\s)")
_PACK_OR_MEDIUM_RE = re.compile(
    r"(?:dose|glas|packung|beutel|tube|\w*öl|essig|wasser|lake|salz|saft)", re.IGNORECASE
)
_PREPOSITIONS = frozenset({"ab", "als", "am", "auf", "aus", "bei", "für", "im", "in", "von", "vom"})
# "1 ganz reife Tomate" is a food, unlike "(oder ganz)".
_HOW_RIPE = frozenset({"ganz", "halb"})
_MAX_WORDS_BEHIND = 4
# How much a pack holds is no food: "oder Füllmenge 400 g".
_PACK_SIZE_RE = re.compile(r"(?:füllmenge|(?:abtropf|füll|netto|brutto)gewicht)\W*")


def alternative_name(text: str, name_of: Callable[[str], str]) -> str | None:
    """The canonical name of the food behind "oder", or None when *text* names no food.

    None for "mehr", "1 Prise mehr", "nach Belieben", for the same food in another state
    ("getrocknet", "TK") and for a choice of its own or a sentence.
    """
    # "ein kleines Stück Butter" is an amount like "1 kleines Stück Butter".
    text = _ARTICLE_RE.sub("1 ", text.strip(), count=1) if _ARTICLE_RE.match(text) else text.strip()
    words = text.lower().split()
    if not words or words[0] in NOT_A_FOOD or _PACK_SIZE_RE.fullmatch(words[0]):
        return None
    name = name_of(text)
    # "200 g andere Nudeln" is as open as "andere Nudeln", and "Hafer-" is half a word.
    if not name or name.split()[0] in NOT_A_FOOD - _HOW_RIPE or name.endswith("-"):
        return None
    # "Gemüse-/Hühnerbrühe" and "Gemüse- und Hühnerbrühe" are one alternative of two foods: each
    # must be a food.
    names = [name] if " oder " in text else named_foods(name)
    if all(names_one_food(n) for n in names) or _is_described_food(text, name):
        return name
    return None


def names_a_known_food(name: str) -> bool:
    """Whether *name* is a food the app knows, not "% fett" or "in bio-qualität"."""
    first = name.split(maxsplit=1)[0]
    return first.isalpha() and first not in _PREPOSITIONS and department_of(name) != OTHER


def _is_described_food(text: str, name: str) -> bool:
    """Whether a longer *name* is one food with words about it: "fein gehackte getrocknete
    tomaten", "kichererbsen aus der dose", not "reste vom vortag verwenden"."""
    food, *behind = _BEHIND_FOOD_RE.split(name, maxsplit=1)
    words = food.split()
    while len(words) > 1 and only_describes(words[0]):
        words = words[1:]
    # "fertig gekocht aus dem Beutel" is the food in front, only bought another way.
    if not names_one_food(" ".join(words)) or only_describes(words[-1]):
        return False
    if not behind:
        return True
    in_front = _INNER_BRACKET_RE.sub("", text).split(",")[0].split()
    if not in_front:
        return False
    last = in_front[-1]
    return len(behind[0].split()) <= _MAX_WORDS_BEHIND and (
        _CAPITAL_RE.match(last) is not None
        or _PACK_OR_MEDIUM_RE.fullmatch(last) is not None
        or (_CAPITAL_RE.search(text) is None and department_of(words[-1]) != OTHER)
    )
