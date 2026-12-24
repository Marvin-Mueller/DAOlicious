"""Words that name a kind or a cut only behind some foods: "Kalbsschnitzel, Nuss"."""

from __future__ import annotations

import re

from daolicious_ingest.describing_words import only_describes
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
_KINDS_BEHIND_NAME: tuple[tuple[re.Pattern[str], frozenset[str]], ...] = (
    (
        re.compile(r"\b(?:freiland|bio|hühner|land|wachtel)?-?ei(?:er|ern)?\b"),
        frozenset({"eigelb", "eiweiss", "eiweiß"}),
    ),
    # The oxheart tomato and the pointed cabbage.
    (re.compile(r"tomaten?\b|\b(?:spitz|weiss|weiß)?kohl\b"), frozenset({"ochsenherz"})),
    (re.compile(r"schoko|kuvertüre|couverture"), frozenset({"vollmilch", "zartbitter"})),
)


def kinds_behind(text: str, name: str) -> frozenset[str]:
    """The words that are a part or kind behind the food *text* with the canonical *name*.

    The meat may stand in a note ("Plätzli, vom Kalb, Nuss"), the egg only in the name itself
    ("Mehl, ein Ei gross").
    """
    # ``form_in_front`` names these dried, so the note may go; behind any other food it is a gap.
    is_named_dried = "," not in text and name in DRIED_FOODS
    return frozenset({"sonnengetrocknet"} if is_named_dried else ()).union(
        _CUTS_BEHIND_MEAT if _is_plain_meat(text.lower()) else (),
        *(kinds for food, kinds in _KINDS_BEHIND_TEXT if food.search(text.lower())),
        *(kinds for food, kinds in _KINDS_BEHIND_NAME if food.search(name.lower())),
    )


def _is_plain_meat(text: str) -> bool:
    """ "500 g mageres Rindfleisch vom Weiderind", whatever notes follow behind a comma."""
    food = _SAYS_MORE_RE.split(_NEXT_PART_RE.split(text, maxsplit=1)[0], maxsplit=1)[0]
    words = [word for word in food.split() if not only_describes(word)]
    return bool(words) and _PLAIN_MEAT_RE.fullmatch(words[-1]) is not None
