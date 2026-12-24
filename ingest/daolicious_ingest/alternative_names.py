"""The food behind "oder" ("oder 1 Dose Kichererbsen aus dem Glas"), told apart from a mere note."""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.either_or import NOT_A_FOOD, named_foods, names_one_food

_CAPITAL_RE = re.compile(r"[A-ZÄÖÜ]")
_INNER_BRACKET_RE = re.compile(r"\s*\([^()]*\)")
# "ein kleines Stück Butter" is an amount like "1 kleines Stück Butter"; "ein paar" is read later.
_ARTICLE = r"ein(?:e[mnrs]?)?\s+"
_WORDED_AMOUNTS = (
    (re.compile(rf"{_ARTICLE}bisschen\s+", re.IGNORECASE), ""),
    (re.compile(rf"{_ARTICLE}halbe[nrs]?\s+", re.IGNORECASE), "1/2 "),
    (
        re.compile(
            rf"{_ARTICLE}(?:(?:gut|kräftig|ordentlich)e[nrs]?\s+)?(?!paar\b)", re.IGNORECASE
        ),
        "1 ",
    ),
)
_SPACED_FRACTION_RE = re.compile(r"(?<=\d)\s*/\s*(?=\d)")
# Where the words about the food begin: "Kichererbsen | aus der Dose", "Schokolade | mit Nüssen".
_BEHIND_FOOD_RE = re.compile(r"\s+(?=(?:aus|in|im|mit|vom|von|nach|ohne|am)\s)")
_PACK_OR_MEDIUM_RE = re.compile(
    r"(?:dose|glas|packung|beutel|tube|\w*öl|essig|wasser|lake|salz|saft)", re.IGNORECASE
)
_PREPOSITIONS = frozenset({"ab", "als", "am", "auf", "aus", "bei", "für", "im", "in", "von", "vom"})
# What to do, how much of it and which kind: "Weglassen", "Rezept siehe unten", "Doppelte Menge".
_NO_FOOD_WORD_RE = re.compile(
    r"[\W\d]+|weglassen|weggelassen|einfach|siehe|oben|unten|rezepte?|tipps?|verdünnen|ersetzen"
    r"|verwenden|nehmen|selbe[rn]|selbst|gemacht\w*|doppelte?|menge|geschmack|belieben|bedarf"
    r"|fettgehalt|type?|vollkorn|halbfett|\S*temperatur|\S*qualität"
)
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
    text = _with_number(_SPACED_FRACTION_RE.sub("/", text.strip()))
    words = text.lower().split()
    if not words or words[0] in NOT_A_FOOD or _PACK_SIZE_RE.fullmatch(words[0]):
        return None
    name = name_of(text)
    # "200 g andere Nudeln" is as open as "andere Nudeln", and "Hafer-" is half a word.
    if not name or name.split()[0] in NOT_A_FOOD - _HOW_RIPE or name.endswith("-"):
        return None
    if _says_no_food(name):
        return None
    # "Gemüse-/Hühnerbrühe" and "Gemüse- und Hühnerbrühe" are one alternative of two foods: each
    # must be a food.
    names = [name] if " oder " in text else named_foods(name)
    if all(names_one_food(n) for n in names) or _is_described_food(text, name):
        return name
    return None


def _with_number(text: str) -> str:
    """ "eine halbe Dose Mais" as "1/2 Dose Mais"."""
    for worded, number in _WORDED_AMOUNTS:
        if said := worded.match(text):
            return number + text[said.end() :]
    return text


def _says_no_food(name: str) -> bool:
    """Whether *name* is a share, an instruction or a state: "% fett", "weglassen", "vegan".

    Any other noun may be a food, also one the app does not know: it then leaves a gap.
    """
    words = name.split()
    return (
        name.startswith("%")
        or all(
            _NO_FOOD_WORD_RE.fullmatch(word) or word in _PREPOSITIONS or only_describes(word)
            for word in words
        )
        # "in bio-qualität" is none, "in öl eingelegte sardellen" is one.
        or (words[0] in _PREPOSITIONS and department_of(words[-1]) == OTHER)
    )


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
