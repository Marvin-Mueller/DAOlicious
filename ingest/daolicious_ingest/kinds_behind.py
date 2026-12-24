"""Words that name a kind or a cut only behind some foods: "Kalbsschnitzel, Nuss"."""

from __future__ import annotations

import re

from daolicious_ingest.describing_words import (
    HOLDS_MORE_RE,
    names_another_food,
    only_describes,
)
from daolicious_ingest.parts_of_a_food import PARTS_OF_A_FOOD
from daolicious_ingest.spellings import DRIED_FOODS

# Words that are a part or kind only behind some foods, and a food of their own behind any other:
# "Kalbsschnitzel, Nuss" is the cut, "Schokolade, Nuss" is not; "Hackfleisch, Rind" is one food,
# "Zwiebeln, Rind" is two.
_MEAT_CUT = (
    r"fleisch|schnitzel|braten|\bhack|\bfilet|steak|geschnetzelte|plätzli|kotelett|wurst|würst"
    r"|ragout|gulasch|voressen"
)
_KINDS_BEHIND_TEXT: tuple[tuple[re.Pattern[str], frozenset[str]], ...] = (
    (
        re.compile(rf"kalb|rind(?!e)|schwein|lamm|hirsch|reh|{_MEAT_CUT}"),
        frozenset({"nuss"}),
    ),
    (
        re.compile(rf"{_MEAT_CUT}|gehacktes|entrec[oô]te|medaillon|roulade|roastbeef|ossobuco"),
        frozenset({"kalb", "lamm", "rind", "schwein"}),
    ),
)
# The plain meat and nothing else: "Rindsbouillon", "Fleischtomaten", "Hackfleisch" and "Rehrücken"
# are foods next to which a roast is a second one.
_PLAIN_MEAT_RE = re.compile(
    r"(?:bio-?)?(?:(?:rind|kalb|schweine?|lamm|hirsch|reh|wild|siede?|suppen|schmor)?fleisch"
    r"|rind|kalb|schwein|lamm|hirsch|reh)"
)
_NEXT_PART_RE = re.compile(r"[,;(]")
# What follows says more of the food in front: "Rindfleisch vom Weiderind", "Suppe mit Rindfleisch".
_SAYS_MORE_RE = re.compile(r"(?:^|\s)(?:am|aus|für|im|in|mit|ohne|vo[nm]|zu[mr]?)(?:\s|$)")
# "Rindfleisch, Tafelspitz". No cut that names its animal ("Schweinsbraten") or is more than meat
# ("Sauerbraten"): that is a food of its own.
_CUTS = """
    braten halsbraten nackenbraten rollbraten schmorbraten schulterbraten
    entrecote entrecôte hochrippe hohrücken kotelett medaillon rib-eye ribeye roulade tafelspitz
"""
_CUTS_BEHIND_MEAT = frozenset(cut + end for cut in _CUTS.split() for end in ("", "n", "en", "s"))
# "am Stück", "in Scheiben", "z. B.": between a cut and a word that leaves it as it is.
_SMALL_WORDS = frozenset({"am", "in", "z", "b", "z.b"})
# Mince and seasoned meat are rated by themselves, not like the piece they were made from.
_CHANGES_A_CUT_RE = re.compile(
    rf"{HOLDS_MORE_RE.pattern}|gehackt|gehäckselt|gemahlen|püriert|würz|scharf", re.IGNORECASE
)
# "…, Rouladen (gefüllt)". Longest first, so that "Koteletts" is not cut short.
_CUT_WITH_BRACKET_RE = re.compile(
    rf"([,;]\s*(?:{'|'.join(sorted(_CUTS_BEHIND_MEAT, key=lambda cut: (-len(cut), cut)))}))"
    r"\s*\(([^()]+)\)",
    re.IGNORECASE,
)
# "gespickt", "paniert", "umwickelt": not listed as harmless, so the cut keeps it.
_PARTICIPLE_RE = re.compile(r"\w*(?:ge\w+|ier|wickel)t")
_KINDS_BEHIND_NAME: tuple[tuple[re.Pattern[str], frozenset[str]], ...] = (
    (
        re.compile(r"\b(?:freiland|bio|hühner|land|wachtel)?-?ei(?:er|ern)?\b"),
        frozenset({"eigelb", "eiweiss", "eiweiß"}),
    ),
    # No other fat, and no "Erdnussbutter": there the flakes are a second food.
    (re.compile(r"\bbutter\b"), frozenset({"flöckchen", "butterflöckchen", "butterwürfel"})),
    # The oxheart tomato and the pointed cabbage.
    (re.compile(r"tomaten?\b|\b(?:spitz|weiss|weiß)?kohl\b"), frozenset({"ochsenherz"})),
    (re.compile(r"schoko|kuvertüre|couverture"), frozenset({"vollmilch", "zartbitter"})),
)


def kinds_behind(text: str, name: str, piece: str) -> frozenset[str]:
    """The words of *piece* that are a part or kind of the food *text* with the canonical *name*.

    The meat may stand in a note ("Plätzli, vom Kalb, Nuss"), the egg only in the name itself
    ("Mehl, ein Ei gross").
    """
    # ``form_in_front`` names these dried, so the note may go; behind any other food it is a gap.
    is_named_dried = "," not in text and name in DRIED_FOODS
    return frozenset({"sonnengetrocknet"} if is_named_dried else ()).union(
        _CUTS_BEHIND_MEAT if _is_plain_meat(text.lower()) and _is_plain_cut(piece) else (),
        *(kinds for food, kinds in _KINDS_BEHIND_TEXT if food.search(text.lower())),
        *(kinds for food, kinds in _KINDS_BEHIND_NAME if food.search(name.lower())),
    )


def _is_plain_meat(text: str) -> bool:
    """ "500 g mageres Rindfleisch vom Weiderind", whatever notes follow behind a comma."""
    food = _SAYS_MORE_RE.split(_NEXT_PART_RE.split(text, maxsplit=1)[0], maxsplit=1)[0]
    words = [word for word in food.split() if not only_describes(word)]
    return bool(words) and _PLAIN_MEAT_RE.fullmatch(words[-1]) is not None


def _is_plain_cut(piece: str) -> bool:
    """ "magerer Tafelspitz am Stück", but not "geräuchertes Kotelett" or "gefüllte Rouladen".

    Every other word must be known to leave the meat as it is: a cut dropped by mistake would take
    its histamine or its filling along without a trace.
    """
    words = [word.strip(".:") for word in piece.lower().split()]
    return all(
        word in _CUTS_BEHIND_MEAT
        or word in PARTS_OF_A_FOOD
        or word in _SMALL_WORDS
        or (
            only_describes(word)
            and not names_another_food(word)
            and not _CHANGES_A_CUT_RE.search(word)
        )
        for word in words
    )


def states_of_cuts_out_of_brackets(text: str) -> str:
    """ "Rindfleisch, Rouladen (gefüllt)" as "Rindfleisch, Rouladen gefüllt"."""
    return _CUT_WITH_BRACKET_RE.sub(
        lambda cut: f"{cut[1]} {cut[2]}" if _changes_a_cut(cut[2]) else cut[0], text
    )


def with_states_of_cuts(parts: list[str]) -> list[str]:
    """The comma *parts* with "Kotelett, geräuchert" behind a plain meat as one part.

    Read one by one, the cut would be a note of the meat and take its state along.
    """
    joined: list[str] = []
    for part in parts:
        if (
            len(joined) > 1
            and _is_plain_meat(joined[-2].lower())
            and joined[-1].lower() in _CUTS_BEHIND_MEAT
            and _changes_a_cut(part)
        ):
            joined[-1] += f" {part}"
        else:
            joined.append(part)
    return joined


def _changes_a_cut(state: str) -> bool:
    says_how = only_describes(state) or _PARTICIPLE_RE.fullmatch(state) is not None
    return says_how and not _is_plain_cut(state)
