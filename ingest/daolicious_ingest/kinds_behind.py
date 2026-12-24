"""Words that name a kind or a cut only behind some foods: "Kalbsschnitzel, Nuss"."""

from __future__ import annotations

import re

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
        # A cut of the meat in front: "Rindfleisch, Tafelspitz".
        re.compile(r"fleisch|kalb|rind(?!e)|schwein|lamm|hirsch|reh"),
        frozenset(
            {"braten", "entrecote", "entrecôte", "hohrücken", "kotelett", "roulade", "tafelspitz"}
        ),
    ),
    (
        re.compile(rf"{_MEAT_CUT}|gehacktes|entrec[oô]te|medaillon|roulade|roastbeef|ossobuco"),
        frozenset({"kalb", "lamm", "rind", "schwein"}),
    ),
)
_KINDS_BEHIND_NAME: tuple[tuple[re.Pattern[str], frozenset[str]], ...] = (
    (
        re.compile(r"\b(?:freiland|bio|hühner|land|wachtel)?-?ei(?:er|ern)?\b"),
        frozenset({"eigelb", "eiweiss", "eiweiß"}),
    ),
    (re.compile(r"schoko|kuvertüre|couverture"), frozenset({"vollmilch", "zartbitter"})),
)


def kinds_behind(text: str, name: str) -> frozenset[str]:
    """The words that are a part or kind behind the food *text* with the canonical *name*.

    The meat may stand in a note ("Plätzli, vom Kalb, Nuss"), the egg only in the name itself
    ("Mehl, ein Ei gross").
    """
    return frozenset().union(
        *(kinds for food, kinds in _KINDS_BEHIND_TEXT if food.search(text.lower())),
        *(kinds for food, kinds in _KINDS_BEHIND_NAME if food.search(name.lower())),
    )
