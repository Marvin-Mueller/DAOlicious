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
# geschnitten") except a milk product or plain water right there. A comma or "und" starts another
# step or says what it is served in ("eingelegt, in Joghurt").
_AMOUNT = (
    r"(?:(?:ca\.?|etwa|rund|gut|knapp)\s+)?(?:\d[\d.,/]*|[¼½¾])\s*(?:-\s*\d+\s*)?"
    r"(?:ml|cl|dl|l|liter|g|kg|el|tl|tassen?|bechern?)\s+"
)
_SOAKED_RE = re.compile(
    r"\s+(?:(?!(?:in|und|dann|danach|anschlie(?:ß|ss)end)\s)[^\s,;]+\s+){0,7}?"
    rf"in\s+(?:{_AMOUNT}|(?:[^\W\d_]+e[mrs]|ein|etwas|viel|wenig|reichlich|warm|kalt)\s+)*"
    r"(?:(?P<water>(?:eis|leitungs|mineral)?wasser)"
    r"|[\w-]*(?:milch|sahne|rahm|obers|jogh?urt|quark|kefir|molke|skyr|schmand))\b"
    r"(?!\s+(?:(?!und\s)[^\s,;]+\s+)?(?:ab|aus|ge|blan)[^\W\d_]*(?:t|en)\b)",
    re.IGNORECASE,
)
_WITHOUT_RE = re.compile(r"\bohne\s+[^\s,;]+", re.IGNORECASE)
_PICKLING_RE = re.compile(r"essig|marinade|(?:lake|sud)\b", re.IGNORECASE)
# Water with anything in it is not plain; a noun behind "und" or a comma is one more thing in it.
_NOT_PLAIN_RE = re.compile(
    r"(?i:salz|zucker|sauer|saur|s(?:ä|ae)uer|(?:ö|oe)l\b|\bmit\b)|[&+]|(?:,|\bund)\s+[A-ZÄÖÜ]"
)
# In front of "eingelegt" these settle it, whatever follows.
_SAID_PICKLED_RE = re.compile(rf"sauer|\b{_IN_MEDIUM}", re.IGNORECASE)

_BEHIND_A_COMMA_RE = re.compile(
    rf"(?P<food>(?:{_DESCRIBING})?{_VEGETABLE})\s*,\s*(?P<how>(?:{_IN_MEDIUM})?{_HOW})"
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

# One vegetable per entry, with the names it goes by.
_KINDS = (
    r"gurke",
    r"zwiebel",
    r"schalotte",
    r"karotte|m(?:ö|oe)hre|r(?:ü|ue)ebli",
    r"artischocke",
    r"peperoni|peperoncini|pepperoni|pfefferoni|pfefferone",
    r"paprika",
    r"jalape[nñ]o",
    r"chili",
    r"k(?:ü|ue)rbis|hokkaido|butternut",
    r"sellerie",
    r"rettich|daikon",
    r"radieschen",
    r"blumenkohl",
    r"kohlrabi",
    r"wei(?:ss|ß)(?:kohl|kabis|kraut)",
    r"bete|beete|rande",
    r"maisk(?:ö|oe)lbchen|maiskolben",
    r"zucchini|zucchetti",
    r"gemüse",
)
_KIND_RES = tuple(re.compile(kind) for kind in _KINDS)
_PIECES = (
    r"(?:schoten?|ringe?n?|w(?:ü|ue)rfel(?:chen|n)?|streifen|scheiben?|st(?:ü|ue)cke?n?|stifte?n?"
    r"|spalten?|schnitze?n?|raspeln?|r(?:ö|oe)schen|knollen?|stangen?|k(?:ö|oe)pfe?|herz(?:en)?"
    r"|b(?:ö|oe)den|fleisch|filets?|p(?:ü|ue)ree|mus|nudeln|spaghetti)"
)
_FRESH_RES = tuple(
    re.compile(rf"[\w-]*(?:{kind})(?:[nse]|en|chen|se)?-?{_PIECES}?") for kind in _KINDS
)
# Pickles and spices by their own names.
_NOT_FRESH_RE = re.compile(
    r"\b(?:essig|gew(?:ü|ue)rz|salz|senf|sauer|silber)-?[gz]"
    r"|\b(?:dill|delikate(?:ss|ß)|honig|knoblauch|fass|spreewald)-?gurke|spreew(?:ä|ae)lder"
    r"|(?:rosen|r(?:ä|ae)ucher|gew(?:ü|ue)rz)-?paprika|edels(?:ü|ue)(?:ss|ß)|rosenscharf"
    r"|ger(?:ä|ae)uchert|gemahlen|getrocknet"
)


def only_soaked(how: str, behind: str) -> bool:
    """Is the food only soaked, by the words around "eingelegt" ("in Buttermilch")?"""
    match = None if _SAID_PICKLED_RE.search(how) else _SOAKED_RE.match(behind)
    if match is None:
        return False
    said = _WITHOUT_RE.sub("", behind)
    return not _PICKLING_RE.search(said) and not (match["water"] and _NOT_PLAIN_RE.search(said))


def pickled_in_front(text: str) -> str | None:
    """ "Rote Zwiebeln, sauer eingelegt" as "eingelegte rote zwiebeln", else None."""
    match = _BEHIND_A_COMMA_RE.match(text)
    if match is None or only_soaked(match["how"], text[match.end() :]):
        return None
    ending = "r" if match["er"] else "s" if match["es"] else ""
    return f"eingelegte{ending} {match['food'].lower()}"


def pickled_vegetable(name: str) -> tuple[str, str] | None:
    """The vegetable of a pickled one, as named and bare, or None: "eingelegte rote perlzwiebeln"
    is ("perlzwiebel", "zwiebel").

    Neither the pickling nor a colour may match a title: "Burger mit eingelegtem Rettich" is not
    about the onions on it, and "Rotes Curry" is not about red ones.
    """
    match = _IN_FRONT_RE.fullmatch(name) or _BEHIND_RE.fullmatch(name)
    if match is None:
        return None
    food = match["food"]
    bare = next(m for kind in _KIND_RES if (m := kind.search(food)))
    return food[: bare.end()], bare.group()


def is_fresh(name: str, head: str, vegetable: str) -> bool:
    """Is a line, ``head`` its last word, the bare ``vegetable``, a kind or a cut of it?

    "Hokkaidokürbis" and "kürbiswürfel" are for "kürbis"; "paprikapulver" is no pepper and
    "essiggurke" not fresh.
    """
    if _NOT_FRESH_RE.search(name):
        return False
    return any(
        fresh.fullmatch(head)
        for kind, fresh in zip(_KIND_RES, _FRESH_RES, strict=True)
        if kind.search(vegetable)
    )
