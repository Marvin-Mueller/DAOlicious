"""Words that name a kind or a cut only behind some foods: "Kalbsschnitzel, Nuss"."""

from __future__ import annotations

import re

from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.spellings import DRIED_FOODS, kept_meat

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
# What follows says more of the food in front: "Rindfleisch vom Weiderind", "Suppe mit Rindfleisch".
_SAYS_MORE_RE = re.compile(r"(?:^|\s)(?:am|aus|für|im|in|mit|ohne|vo[nm]|zu[mr]?)(?:\s|$)")
# "Rindfleisch, Tafelspitz" as the whole line. No cut that names its animal ("Schweinsbraten") or
# is more than meat ("Sauerbraten"): that is a food of its own.
_MEAT_AND_CUT_RE = re.compile(
    r"(?P<meat>[^,;()\[\]]+),\s*"
    r"(?:(?:frisch|ganz|mager|zart)e[nrs]?\s+)?"
    r"(?:(?:hals|nacken|roll|schmor|schulter)?braten|entrec[oô]te|hochrippe|hohrücken|kotelett"
    r"|medaillon|rib-?eye|roulade|tafelspitz)(?:en|n|s)?"
    r"(?:\s+am\s+stück)?\s*",
    re.IGNORECASE,
)
# "Gehacktes", "fein Gehacktes": which words count is up to ``kept_meat``.
_KEPT_AS_NOUN_RE = re.compile(r"\s*(?:\w+\s+)?\w+es\s*")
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


def kinds_behind(text: str, name: str) -> frozenset[str]:
    """The words that are a part or kind of the food *text* with the canonical *name*.

    The meat may stand in a note ("Plätzli, vom Kalb, Nuss"), the egg only in the name itself
    ("Mehl, ein Ei gross").
    """
    # ``form_in_front`` names these dried, so the note may go; behind any other food it is a gap.
    is_named_dried = "," not in text and name in DRIED_FOODS
    return frozenset({"sonnengetrocknet"} if is_named_dried else ()).union(
        *(kinds for food, kinds in _KINDS_BEHIND_TEXT if food.search(text.lower())),
        *(kinds for food, kinds in _KINDS_BEHIND_NAME if food.search(name.lower())),
    )


def without_cut_behind_meat(text: str) -> str:
    """ "Rindfleisch, Tafelspitz" as "Rindfleisch": the cut is the meat in front of it.

    Only when the line holds nothing else. Whatever more it says ("Braten, geräuchert", "Rouladen
    (gefüllt)", "und Braten") may change the cut, and dropped by mistake the cut would take its
    histamine or its filling along without a trace. As a second food it leaves a gap at worst.
    """
    line = _MEAT_AND_CUT_RE.fullmatch(text)
    return line["meat"].rstrip() if line and _is_plain_meat(line["meat"].lower()) else text


def says_how_kept(meat: str, piece: str) -> bool:
    """Whether *piece* names how the *meat* in front is kept: "Rindfleisch, Gehacktes".

    Minced or smoked meat is an entry of its own on the histamine list, which neither word alone
    finds. The two stay apart when the meat would not take the word up.
    """
    kept = kept_meat(f"{meat}, {piece}") if _KEPT_AS_NOUN_RE.fullmatch(piece) else None
    return kept is not None and kept != kept_meat(meat)


def _is_plain_meat(text: str) -> bool:
    """ "mageres Rindfleisch vom Weiderind", but not "Zwiebeln und Rindfleisch"."""
    food = _SAYS_MORE_RE.split(text, maxsplit=1)[0]
    words = [word for word in food.split() if not only_describes(word)]
    return len(words) == 1 and _PLAIN_MEAT_RE.fullmatch(words[0]) is not None
