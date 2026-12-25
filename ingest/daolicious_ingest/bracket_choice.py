"""What a recipe line offers instead of its food: "Reis (oder 1 Dose Kichererbsen (400 g))".

The histamine list only sees the name, so an alternative that is dropped as a note rates the line by
the food in front alone. A bracket joins the name when every alternative in it names a food; with
one that does not, naming only the others would hide it.
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.alternative_names import (
    PACK_SIZE_RE,
    alternative_name,
    food_behind_amount,
    shares_can_with_fish,
    with_number,
)
from daolicious_ingest.amount_and_unit import (
    NUMBER_WORDS,
    UNIT_RE,
    take_amount,
    with_capital_unit,
)
from daolicious_ingest.comma_lists import alternative_mark
from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.either_or import join_choice
from daolicious_ingest.pack_words import PACK
from daolicious_ingest.spellings import form_in_front

_FILLER = r"(?:auch|stattdessen|alternativ|wahlweise|ersatzweise)"
# With one more bracket inside: "(oder Mais (Dose))". A colon or a second word for the choice may
# follow: "(alternativ: Milch)", "(oder auch Milch)".
_BRACKET_OR_RE = re.compile(
    r"\(\s*(?:(?:oder|bzw\.?|beziehungsweise|alternativ)(?:\s*:\s*|\s+)"
    rf"|(?:wahlweise|ersatzweise)(?:\s*:\s*|\s+))(?:{_FILLER}\s*:?\s+)?"
    r"(?P<offered>(?:[^()]|\([^()]*\))+?)\s*\)",
    re.IGNORECASE,
)
_OR_RE = re.compile(r"\s+oder\s+(?![^()]*\))", re.IGNORECASE)
# "(oder Hirse bzw. Mais)", "(oder Hirse / Mais)"; "Raps-/Sonnenblumenöl" has a rule of
# its own, and "1 / 2 dl" is a fraction.
_CHOICE_RE = re.compile(
    r"(?:\s+(?:oder|bzw\.?|beziehungsweise)\s+|(?<![\d\s])\s+/\s+|\s+/\s+(?!\d))(?![^()]*\))",
    re.IGNORECASE,
)
_INNER_BRACKET_RE = re.compile(r"\s*\([^()]*\)")
# "Zwiebel (oder eine kleine rote Zwiebel)": in front of the food of the line these offer no other.
_SIZES = r"kleine|gro(?:ss|ß)e|halbe|ganze"
_SAME_FOOD_RE = re.compile(rf"(?:(?:{_SIZES})[mnrs]?\s+)+")
# "weisse Schokolade" and "roter Kohl" are foods of their own.
_SAME_ONION_RE = re.compile(rf"(?:(?:{_SIZES}|rote|wei(?:ss|ß)e|gelbe)[mnrs]?\s+)+")
_ENDS_WITH_NUMBER_RE = re.compile(
    rf"(?:[\d½¼¾⅓⅔]|\b(?:ein(?:e[nrs]?)?|{'|'.join(NUMBER_WORDS)}))\s*$", re.IGNORECASE
)
# "Butter / 80 ml Öl" and "Hefe bzw. 1 Pck. Trockenhefe" choose too; "1/2" does not.
_JOINED_AMOUNT_RE = re.compile(
    r"(\s+oder\s+|\s+(?:bzw\.?|beziehungsweise)\s+|(?<=[^\d\s])\s*/\s*(?=[\d½¼¾⅓⅔]))(?![^()]*\))",
    re.IGNORECASE,
)
# "Hähnchen / 4 Personen": what is counted here is no food.
_COUNTED_RE = re.compile(
    r"(?:Pers(?:on(?:en)?)?|Port(?:ion(?:en)?)?|Kind(?:er)?|Erwachsenen?|Leute|Gäste|Esser|Stücke?"
    r"|Tagen?|Tage?|Wochen?|Monate?n?|Jahre?n?|Stunden?|Std|Minuten?|Min|Sekunden?|Sek|Grad|Celsius|Watt|Stufe|Bleche?|Hälften?|Viertel|Filets?|\w*[Ll]öffel"
    r"|(?:\w+f|F)orm(?:en)?|Typ(?:e|en)?|Größen?|Groessen?|Grössen?)\b"
)
_PACK_RE = re.compile(PACK, re.IGNORECASE)
_JOINER_IN_FRONT_RE = re.compile(r"(?:und|sowie|oder|mit|plus)\s", re.IGNORECASE)
# The last thing in front of "/": behind the last joiner or comma, without its brackets.
_LAST_PIECE_RE = re.compile(
    r".*(?:[,;:+&]|\b(?:und|mit|plus|sowie|oder|beziehungsweise)\s|\bbzw\.?\s)", re.IGNORECASE
)


def mark_alternatives(text: str, name_of: Callable[[str], str]) -> str:
    """*text* with every "(oder B)" as the mark the comma lists read, see ``alternative_mark``."""
    return _BRACKET_OR_RE.sub(
        lambda b: alternative_mark(_INNER_BRACKET_RE.sub("", b["offered"]), name_of), text
    )


def bracket_alternative(text: str, front: str, name_of: Callable[[str], str]) -> str | None:
    """The canonical names in a bracket "(oder B)" or "(oder B oder C)", joined with "oder".

    "Rahm (oder Milch)" -> "milch", "Zitrone (oder 2 Limetten)" -> "limetten" (the amount is
    the alternative's own and is dropped). None for no such bracket, for more than one, and when
    any alternative names no food ("(oder mehr)", "(oder nach Belieben)"), only the food in
    another state ("(oder getrocknet)", "(oder TK)") or a sentence. *front* is the food in front.
    """
    brackets = list(_BRACKET_OR_RE.finditer(text))
    if len(brackets) != 1:
        return None
    names = _names_in(brackets[0], name_of)
    same = _SAME_ONION_RE if front.endswith(("zwiebel", "schalotte")) else _SAME_FOOD_RE
    found = [n for n in names if n and not same.fullmatch(n.removesuffix(front))]
    return " oder ".join(dict.fromkeys(found)) if len(found) == len(names) else None


def bracket_alternatives(text: str, name_of: Callable[[str], str]) -> list[str]:
    """Every alternative in the brackets of one food of a rewritten joined line.

    Such a line lost the amount that left a gap, so what can be read is named, also when another
    alternative cannot.
    """
    names = [n for bracket in _BRACKET_OR_RE.finditer(text) for n in _names_in(bracket, name_of)]
    return list(dict.fromkeys(filter(None, names)))


def without_own_amounts(text: str, name_of: Callable[[str], str]) -> str:
    """ "Reis oder 1 Dose Mais" as "Reis oder Mais": the amount is no part of the second name.

    What the pack adds to the rating is read from the written line. An amount that is not read
    completely stays, and so does one that tells two equal foods apart ("Mais oder 1 Dose Mais").
    """
    first, *others = _choices(text)
    line, foods = first, [first]
    joiners, offered = others[::2], others[1::2]
    # Behind "oder" stands a food of its own, "bzw." may only name what else is in the can.
    behind_bzw = [
        "" if _OR_RE.fullmatch(joiner) else other
        for joiner, other in zip(joiners, offered, strict=True)
    ]
    for joiner, other, after in zip(joiners, offered, [*behind_bzw, ""][1:], strict=True):
        # "1 oder 2 Zwiebeln" and "Knoblauch, eine oder zwei Zehen" leave the choice of the amount.
        food = None if _ENDS_WITH_NUMBER_RE.search(foods[-1]) else food_behind_amount(other)
        if food and shares_can_with_fish(other, after):
            food = None
        is_or = _OR_RE.fullmatch(joiner) is not None
        if food and (name_of(food) in map(name_of, foods) or not (is_or or _is_other(food, foods))):
            food = None
        # "Teig oder Becher und Butter": the unit named nothing, so its joiner goes with it.
        joined = " " if _JOINER_IN_FRONT_RE.match(food or "") else " oder "
        line += f"{joiner if food is None else joined}{food or other}"
        foods.append(food or other)
    return line


def _choices(text: str) -> list[str]:
    """The foods to choose from with what joins them; an amount given twice stays one."""
    first, *others = _JOINED_AMOUNT_RE.split(text)
    parts = [first]
    for joiner, other in zip(others[::2], others[1::2], strict=True):
        if "/" in joiner and not _ends_with_food(parts[-1]):
            parts[-1] += joiner + other
        else:
            parts += [joiner, other]
    return parts


def _ends_with_food(text: str) -> bool:
    """Whether a food stands in front of "/": "200 g Butter / 80 ml Öl", not "1 Dose / 150 g Lachs".

    False also where that cannot be told ("1 Filet/150 g Lachs"): the "/" then stays as written.
    """
    piece = _INNER_BRACKET_RE.sub("", _LAST_PIECE_RE.sub("", text))
    amount, unit, food = take_amount(with_capital_unit(with_number(piece.strip())))
    words = food.split()
    return (
        bool(words)
        and words[-1][:1].isupper()
        and not _is_no_food(words[-1])
        and (amount is None or unit is not None or len(words) > 1)
    )


def _is_no_food(text: str) -> bool:
    """A unit, a pack, what is counted or a description: "Dose", "Personen", "Type 405", "Weich"."""
    return (
        _COUNTED_RE.match(text) is not None
        or _PACK_RE.fullmatch(text) is not None
        or UNIT_RE.fullmatch(text) is not None
        or PACK_SIZE_RE.match(text.lower()) is not None
        or only_describes(text)
    )


def _is_other(food: str, foods: list[str]) -> bool:
    """Whether "/" or "bzw." offers *food* instead: "Butter / 80 ml Öl", not "/ 3 oz"."""
    names = [one.strip().lower() for one in (*foods, food)]
    return (
        food != food.lower() and not _is_no_food(food) and join_choice(names) != " und ".join(names)
    )


def kept_choice(text: str) -> str:
    """ "Reis oder Lachs, geräuchert" as "Reis oder räucherlachs".

    The state may be said of either food, so each that is listed in that form takes it.
    """
    front, comma, state = text.partition(",")
    options = _OR_RE.split(front)
    if not comma or len(options) == 1:
        return text
    written = [f"{option},{state}" for option in options]
    kept = [form_in_front(one) for one in written]
    if kept == written:
        return text
    return " oder ".join(
        option if form == one else form
        for option, one, form in zip(options, written, kept, strict=True)
    )


def _names_in(bracket: re.Match[str], name_of: Callable[[str], str]) -> list[str | None]:
    return [alternative_name(offered, name_of) for offered in _CHOICE_RE.split(bracket["offered"])]
