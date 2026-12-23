"""Vegetables a line calls pickled ("rote Zwiebeln, sauer eingelegt", "eingelegte Paprika").

The twin of PickledVegetables.cs, which rates the names: both know the same vegetables, media and
describing words.
"""

from __future__ import annotations

import re

# Any other word next to the vegetable can be a second food ("eingelegte Heringe Zwiebeln").
_DESCRIBING = (
    r"(?:(?:(?:hell|dunkel)?(?:rot|gelb|gr(?:ü|ue)n|orangen?|violett|schwarz|wei(?:ss|ß)|bunt)"
    r"|gemischt|klein|gro(?:ss|ß)|jung|fein|ganz|halb|halbiert|frisch|zart|dick|d(?:ü|ue)nn|lang|rund"
    r"|knackig|w(?:ü|ue)rzig|pikant|mild|scharf|s(?:ü|ue)(?:ss|ß)|sauer|saur"
    r"|t(?:ü|ue)rkisch|griechisch|italienisch|japanisch|koreanisch|asiatisch"
    r"|gesch(?:ä|ae)lt|geschnitten|gehobelt|gew(?:ü|ue)rfelt|geviertelt|gegrillt|ger(?:ö|oe)stet|gekocht)"
    r"e[nmrs]?|mini|baby|bio|lila|rosa)\s+"
)
_VEGETABLE = (
    r"[\w-]*?(?:(?P<er>k(?:ü|ue)rbis|sellerie|rettich|daikon|blumenkohl|kohlrabi|wei(?:ss|ß)(?:kohl|kabis))"
    r"|(?P<es>wei(?:ss|ß)kraut)"
    r"|gurken?|zwiebel(?:n|chen|ringe?)?|schalotten?|karotten?|m(?:ö|oe)hren?|r(?:ü|ue)ebli|rettiche"
    r"|artischocken?(?:herz(?:en)?|b(?:ö|oe)den)?|peperoni|peperoncini|pepperoni|pfefferoni|pfefferonen"
    r"|paprika(?:schoten?)?|jalape[nñ]os?|chilis?|chilischoten?|radieschen|bete|beete|randen?"
    r"|maisk(?:ö|oe)lbchen|maiskolben|zucchini|zucchetti)"
)
# In front of "eingelegt" only these pickle; in milk, buttermilk or water a vegetable is soaked.
_MEDIUM = (
    r"(?:(?:[^\W\d_]+e[mr]|etwas|viel|wenig)\s+)*"
    r"(?:[\w-]*(?:essig|essigsud|(?:ö|oe)l|lake|salz|salzwasser)|marinade|sud)"
)
_BESIDE = r"(?:zucker|wasser|dill|senf|kr(?:ä|ae)utern?|gew(?:ü|ue)rzen?)"
_IN_MEDIUM = (
    rf"in\s+(?:{_BESIDE}\s*(?:,|und|&|\+)\s*)*{_MEDIUM}"
    rf"(?:\s*(?:,|und|&|\+)\s*(?:{_MEDIUM}|{_BESIDE}))*\s+"
)
_HOW = (
    r"(?:(?:selbst|selber|hausgemacht|frisch|leicht|mild|scharf|pikant|w(?:ü|ue)rzig"
    r"|s(?:ü|ue)(?:ss|ß)|sauer|s(?:ü|ue)(?:ss|ß)sauer)(?:\s*-\s*|\s+(?:und\s+)?))*"
    r"(?:(?:s(?:ü|ue)(?:ss|ß)-?)?sauer|selbst)?"
)
# Behind "eingelegt" everything still says pickled ("in Zucker und Essig", "im Glas", "und in Stifte
# geschnitten") except a medium known to soak only. A comma or "und" before it starts another step
# ("eingelegt, in Wasser abgespült"), unless the medium ends the line.
_SOAKED_RE = re.compile(
    r"(?:\s*,\s*(?=in\s[^,;]*$)"
    r"|\s+(?:(?!(?:in|und|dann|danach|anschlie(?:ß|ss)end)\s)[^\s,;]+\s+){0,7}?)"
    r"in\s+(?:(?:[^\W\d_]+e[mr]|ein|etwas|viel|wenig|reichlich|warm|kalt)\s+)*"
    r"(?:(?P<water>(?:eis|leitungs|mineral)?wasser)"
    r"|[\w-]*(?:milch|sahne|rahm|obers|jogh?urt|quark|kefir|molke|skyr|schmand))\b"
    r"(?!\s+(?:[^\s,;]+\s+)?(?:ab|aus|ge|blan)[^\W\d_]*(?:t|en)\b)",
    re.IGNORECASE,
)
_LIST_SPLIT_RE = re.compile(r"\s*(?:[,;&+]|\b(?:und|mit)\b)\s*", re.IGNORECASE)
_PICKLES_IN_WATER_RE = re.compile(
    r"(?:^|\s)[\w-]*(?:essig|sud|(?:ö|oe)l|lake|salz|zucker)$", re.IGNORECASE
)
_PICKLES_IN_MILK_RE = re.compile(r"(?:^|\s)[\w-]*(?:essig|lake)$", re.IGNORECASE)

_BEHIND_A_COMMA_RE = re.compile(
    rf"(?P<food>(?:{_DESCRIBING})?{_VEGETABLE})\s*,\s*(?:{_IN_MEDIUM})?{_HOW}"
    rf"eingelegt(?:e[rs]?|en)?(?=[\s,;(]|$)",
    re.IGNORECASE,
)
_IN_FRONT_RE = re.compile(
    rf"(?:{_DESCRIBING})*(?:{_IN_MEDIUM})?{_HOW}eingelegte[nmrs]?\s+(?:{_DESCRIBING})*"
    rf"(?P<food>{_VEGETABLE}|[\w-]*gemüse)",
    re.IGNORECASE,
)
_BEHIND_RE = re.compile(
    rf"(?:{_DESCRIBING})*(?P<food>{_VEGETABLE}|[\w-]*gemüse)\s+{_HOW}eingelegt", re.IGNORECASE
)
_PIECE_OR_PLURAL_RE = re.compile(
    r"(?<=\w{4})(?:n?(?:schoten?|ringe?|herz(?:en)?|b(?:ö|oe)den)|(?<=zwiebel)chen|(?<=\w)[nse])$"
)

_SOLD_PICKLED_RE = re.compile(
    r"(?:essig|gew(?:ü|ue)rz|salz|senf|sauer|silber)-?[gz]", re.IGNORECASE
)


def only_soaked(behind: str) -> bool:
    """Does what follows "eingelegt" name only something that does not pickle ("in Buttermilch")?"""
    match = _SOAKED_RE.match(behind)
    if match is None:
        return False
    pickles = _PICKLES_IN_WATER_RE if match["water"] else _PICKLES_IN_MILK_RE
    return not any(pickles.search(part) for part in _LIST_SPLIT_RE.split(behind[match.end() :]))


def pickled_in_front(text: str) -> str | None:
    """ "Rote Zwiebeln, sauer eingelegt" as "eingelegte rote zwiebeln", else None."""
    match = _BEHIND_A_COMMA_RE.match(text)
    if match is None or only_soaked(text[match.end() :]):
        return None
    ending = "r" if match["er"] else "s" if match["es"] else ""
    return f"eingelegte{ending} {match['food'].lower()}"


def _bare(vegetable: str) -> str:
    return _PIECE_OR_PLURAL_RE.sub("", vegetable)


def pickled_vegetable(name: str) -> str | None:
    """The bare vegetable of a pickled one ("zwiebel" for "eingelegte rote zwiebeln"), or None.

    Neither the pickling nor a colour may match a title: "Burger mit eingelegtem Rettich" is not
    about the onions on it, and "Rotes Curry" is not about red ones.
    """
    match = _IN_FRONT_RE.fullmatch(name) or _BEHIND_RE.fullmatch(name)
    return _bare(match["food"]) if match else None


def is_fresh(head: str, vegetable: str) -> bool:
    """Is ``head``, the last word of another line, the bare ``vegetable`` or a kind of it?

    "Hokkaidokürbis" is for "kürbi", "paprikapulver" is no pepper and "essiggurke" not fresh.
    """
    return _bare(head).endswith(vegetable) and not _SOLD_PICKLED_RE.match(head)
