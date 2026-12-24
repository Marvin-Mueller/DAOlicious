"""Food that is only patted dry: "Lachsfilet, aufgetaut und getrocknet" is fresh fish.

"Getrocknet" names the dried product, which is another entry on the histamine list. Behind a step
that gets fresh food ready to cook it is one more of those steps.
"""

import re

_STEP_RE = re.compile(r"\s*(?:[,;/&+]|\bund\b)\s*", re.IGNORECASE)
# "Luftgetrocknet" and "gedörrt" are always the dried product.
_DRIED_RE = re.compile(r"(?:[^\W\d_]+\s+)?getrocknet(?:e[rsnm]?)?", re.IGNORECASE)
# Steps that dried food goes through too: how it is cut, seasoned, cooked or kept, and what it is.
_ALSO_OF_DRIED_FOOD = (
    r"(?!\w*(?:schnitten|schnetzelt|hackt|w(?:ü|ue)rfelt|halbiert|viertelt|teilt|kleinert|hobelt"
    r"|raspelt|rieben|mahlen|steint|kernt|salzen|pfeffert|w(?:ü|ue)rzt|mariniert|legt|p(?:ö|oe)kelt"
    r"|r(?:ä|ae)uchert|beizt|trocknet|d(?:ö|oe)rrt|presst|kocht|garten?|reift|fangen|erntet|lagert"
    r"|z(?:ü|ue)chtet|mischt)(?!\w))"
)
# Any other step by its shape: "gewaschen", "aufgetaut", "entgrätet", "filetiert", "küchenfertig".
_KITCHEN_STEP = (
    rf"(?<![\w-]){_ALSO_OF_DRIED_FOOD}"
    r"(?:(?:ab|auf|aus|vor)?ge[a-zäöüß]{{2,}}(?:t|en)|ent[a-zäöüß]{{2,}}t|[a-zäöüß]{{3,}}iert"
    r"|(?:ge)?s(?:ä|ae)ubert|ausgenommen|k(?:ü|ue)chenfertig){ending}"
)
_KITCHEN_STEP_RE = re.compile(_KITCHEN_STEP.format(ending=r"(?!\w)"), re.IGNORECASE)
_KITCHEN_STEP_IN_FRONT_RE = re.compile(_KITCHEN_STEP.format(ending=r"e[rsnm]?\s+$"), re.IGNORECASE)


def without_patting_dry(note: str, before: str = "") -> str:
    """ "Gewaschen, getrocknet, geräuchert" as "gewaschen, geräuchert"; other notes stay.

    ``before`` is what stands in front of the food ("gewaschene Forelle, getrocknet").
    """
    is_prepared = _KITCHEN_STEP_IN_FRONT_RE.search(before) is not None
    kept: list[str] = []
    start = 0
    for end in [*_STEP_RE.finditer(note), None]:
        step = note[start : end.start() if end else len(note)]
        if not (is_prepared and _DRIED_RE.fullmatch(step.strip())):
            kept.append(note[start : end.end() if end else len(note)])
        is_prepared = is_prepared or _KITCHEN_STEP_RE.search(step) is not None
        start = end.end() if end else start
    return "".join(kept)
