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
# In milk, buttermilk or water a vegetable is only soaked.
_MEDIUM = r"(?:(?:[^\W\d_]+em|etwas|viel|wenig)\s+)*[\w-]*(?:essig|essigsud|(?:ö|oe)l|lake)"
_IN_MEDIUM = (
    rf"in\s+{_MEDIUM}(?:\s*(?:,|und|&|\+)\s*(?:{_MEDIUM}|zucker|salz|wasser|kr(?:ä|ae)utern?))*\s+"
)
_HOW = (
    r"(?:(?:selbst|selber|hausgemacht|frisch|leicht|mild|scharf|pikant|w(?:ü|ue)rzig"
    r"|s(?:ü|ue)(?:ss|ß)|sauer|s(?:ü|ue)(?:ss|ß)sauer)(?:\s*-\s*|\s+(?:und\s+)?))*"
    r"(?:(?:s(?:ü|ue)(?:ss|ß)-?)?sauer|selbst)?"
)
# "Eingelegt in Ringen" or "im Glas" still says pickled; any other "in …" is what it lay in.
_SOAKED = (
    rf"\s+(?:(?!in\b)[^\s,;]+\s+){{0,3}}?in\s+(?!{_MEDIUM}\b"
    r"|(?:[^\s,;]+e[nmrs]?\s+)*(?:gl(?:as|äsern)|dosen?|ringen?|streifen|scheiben|st(?:ü|ue)cken?|w(?:ü|ue)rfeln?|spalten)\b)"
)

_BEHIND_A_COMMA_RE = re.compile(
    rf"(?P<food>(?:{_DESCRIBING})?{_VEGETABLE})\s*,\s*(?:{_IN_MEDIUM})?{_HOW}"
    rf"eingelegt(?:e[rs]?|en)?(?=[\s,;]|$)(?!{_SOAKED})",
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


_SOAKED_RE = re.compile(_SOAKED, re.IGNORECASE)


def only_soaked(behind: str) -> bool:
    """Does what follows "eingelegt" name something that does not pickle ("in Buttermilch")?"""
    return _SOAKED_RE.match(behind) is not None


def pickled_in_front(text: str) -> str | None:
    """ "Rote Zwiebeln, sauer eingelegt" as "eingelegte rote zwiebeln", else None."""
    match = _BEHIND_A_COMMA_RE.match(text)
    if match is None:
        return None
    ending = "r" if match["er"] else "s" if match["es"] else ""
    return f"eingelegte{ending} {match['food'].lower()}"


def pickled_vegetable(name: str) -> str | None:
    """The bare vegetable of a pickled one ("zwiebel" for "eingelegte rote zwiebeln"), or None.

    Neither the pickling nor a colour may match a title: "Burger mit eingelegtem Rettich" is not
    about the onions on it, and "Rotes Curry" is not about red ones.
    """
    match = _IN_FRONT_RE.fullmatch(name) or _BEHIND_RE.fullmatch(name)
    return _PIECE_OR_PLURAL_RE.sub("", match["food"]) if match else None
