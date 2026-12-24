"""Food that is only patted dry: "Lachsfilet, aufgetaut und getrocknet" is fresh fish.

"Getrocknet" names the dried product, which is another entry on the histamine list. Behind a step
that gets fresh food ready to cook it is one more of those steps.
"""

import re

_STEP_RE = re.compile(r"\s*(?:[,;/&+]|\bund\b)\s*", re.IGNORECASE)
# "Luftgetrocknet" and "gedörrt" are always the dried product.
_DRIED_RE = re.compile(
    r"(?:(?!(?:luft|sonnen?)\b)[^\W\d_]+\s+)?getrocknet(?:e[rsnm]?)?", re.IGNORECASE
)
# Only steps that clean, thaw or trim fresh food, whatever stands in front of the stem ("abgespült",
# "tiefgekühlt"). Dried food is sulphured, sweetened, cooked, rolled or sorted too, so any other
# step leaves the food dried, the stricter reading.
_KITCHEN_STEP = (
    r"(?<![\w-])(?!un)(?:[a-zäöüß]*(?:waschen|sp(?:ü|ue)lt|braust|putzt|s(?:ä|ae)ubert|reinigt|taut"
    r"|froren|k(?:ü|ue)hlt|tupft|tropft|gr(?:ä|ae)tet|h(?:ä|ae)utet|schuppt|k(?:ö|oe)pft|pariert"
    r"|filetiert)|ausgenommen|k(?:ü|ue)chenfertig"
    r"|(?:gr(?:ä|ae)ten?|haut|schuppen|innereien|sehnen)\s+befreit){ending}"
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
