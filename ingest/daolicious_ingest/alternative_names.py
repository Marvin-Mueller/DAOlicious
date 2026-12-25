"""The food behind "oder" ("oder 1 Dose Kichererbsen aus dem Glas"), told apart from a mere note."""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.alternative_notes import (
    PACK_OR_MEDIUM_RE,
    UNREAD_OPENING_RE,
    says_no_food,
    without_opening,
)
from daolicious_ingest.amount_and_unit import (
    NUMBER_WORDS,
    UNIT_WORD,
    take_amount,
    with_capital_unit,
    without_rough_amount,
)
from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.either_or import NOT_A_FOOD, named_foods, names_one_food
from daolicious_ingest.kept_fish import names_fish
from daolicious_ingest.pack_words import PACK

_CAPITAL_RE = re.compile(r"[A-ZÄÖÜ]")
_INNER_BRACKET_RE = re.compile(r"\s*\([^()]*\)")
# "ein kleines Stück Butter" is an amount like "1 kleines Stück Butter"; "ein paar" is read later.
_ARTICLE = r"ein(?:e[mnrs]?)?\s+"
_WORDED_AMOUNTS = (
    (re.compile(rf"{_ARTICLE}bisschen\s+", re.IGNORECASE), ""),
    (
        re.compile(
            r"(?:die\s?)?(?:gleiche|selbe|entsprechende)\s+menge\s+(?:an\s+)?", re.IGNORECASE
        ),
        "",
    ),
    (re.compile(rf"{_ARTICLE}halbe[nrs]?\s+", re.IGNORECASE), "1/2 "),
    (
        re.compile(
            rf"{_ARTICLE}(?:(?:gut|kräftig|ordentlich)e[nrs]?\s+)?(?!paar\b)", re.IGNORECASE
        ),
        "1 ",
    ),
    *(
        (re.compile(rf"{word}\s+", re.IGNORECASE), f"{number} ")
        for number, word in enumerate(NUMBER_WORDS, start=2)
    ),
)
_NUMBER = r"[\d½¼¾⅓⅔][\d½¼¾⅓⅔.,/]*"
# Amounts the line parser reads only in part: "1 bis 2 EL", "2 x 400 g", "1 Dose à 400 g",
# "etwas Miso", "1 Schluck Rotwein". "etwas mehr" is no amount of a food.
_AMOUNT_IN_FRONT_RE = re.compile(
    rf"{_NUMBER}\s*(?:bis|[-\u2013x\u00d7])\s*(?=\d)"
    rf"|{_NUMBER}\s+\w+\s+(?:à|je|zu|von|mit)\s+(?:(?:ca\.?|etwa|je)\s+){{0,2}}(?=\d)"
    # "1 Dose/150 g Lachs": the pack and its size.
    rf"|{_NUMBER}\s*(?:(?-i:[a-zäöüß]+)\.?\s+)?(?:{UNIT_WORD}|{PACK})\.?\s*/\s*(?:(?:ca\.?|etwa|je|à)\s+)?(?=[\d.,]+\s*(?:k?g|gramm|[mcd]?l)\b)"
    r"|etwas\s+(?!mehr\b|weniger\b|ander|ähnlich)"
    rf"|(?:{_NUMBER}\s+)?(?:schluck|stückchen|löffel)\s+",
    re.IGNORECASE,
)
_CHOSEN_PACK_RE = re.compile(
    r"(?<=\boder )(?P<count>\w+)(?:\s+(?:klein|gro(?:ß|ss))e[nrs]?)?"
    r"(?=\s+(?:dosen?|b(?:ü|ue)chsen?|glas|gläser)\b)",
    re.IGNORECASE,
)
# "1/2 Würfel (21 g) frische Hefe": the same amount once more, in front of the food.
_AMOUNT_AGAIN_RE = re.compile(
    rf"(?P<amount>{_NUMBER}\s*\w+\.?)\s*\(\s*(?:(?:ca\.?|etwa|à|je)\s*)?{_NUMBER}\s*\w{{0,8}}\.?\s*\)\s*",
    re.IGNORECASE,
)
_SPACED_FRACTION_RE = re.compile(r"(?<=\d)\s*/\s*(?=\d)")
# What is left of an amount that was read only in part: "x 400 g", "à 400 ml", "Gläser Sardellen".
_MORE_AMOUNT_RE = re.compile(
    r"(?:x|à|a|bis|mal|zu|je|von|mit)\s*[\d½¼¾⅓⅔]|(?:dosen?|b(?:ü|ue)chsen?|gl(?:a|ä|ae)s(?:er)?|bis)\s",
    re.IGNORECASE,
)
# Where the words about the food begin: "Kichererbsen | aus der Dose", "Schokolade | mit Nüssen".
_BEHIND_FOOD_RE = re.compile(r"\s+(?=(?:aus|in|im|mit|vom|von|nach|ohne|am)\s)")
# "1 ganz reife Tomate" is a food, unlike "(oder ganz)".
_HOW_RIPE = frozenset({"ganz", "halb"})
_MAX_WORDS_BEHIND = 4
_WORD_RE = re.compile(r"[^\W\d_][\w-]*")
# These name what the food stands in for or comes with: "Lachs statt Butter", "Lachs samt Sellerie".
_INSTEAD_OF = ("statt", "anstatt", "anstelle")
_TOGETHER_WITH = ("mit", "samt", "mitsamt", "inkl", "inklusive", "plus", "nebst")
# Where the name of a food ends: "Loup de Mer | in Öl", "Lachs | und Butter", "Aal Sauce | (mild)",
# "Lachs | bei Bedarf", "Lachs | à 150 g".
_NAME_END_RE = re.compile(
    r"\s*[,;:(+&/]|\s+[-\u2013\u2014]\s|\s+(?:à\s*)?[\d½¼¾⅓⅔]|\s+(?:und|oder|sowie|bzw|beziehungsweise"
    r"|respektive|resp|alternativ|ersatzweise|wahlweise|stattdessen|evtl|eventuell|ggf"
    r"|gegebenenfalls|optional|falls|wenn|ca|circa|etwa|je|pro|z|zum|zur|zu|f(?:ü|ue)r|aus|in|im|vom"
    r"|von|nach|ohne|am|auf|an|als|wie|bei|unter|nur|nicht|auch|gern|gerne|au(?:ß|ss)erdem|dann|dazu"
    rf"|{'|'.join((*_INSTEAD_OF, *_TOGETHER_WITH))})(?:\.|(?=\s))",
    re.IGNORECASE,
)
_CAN_RE = re.compile(r"\b(?:dose|b(?:ü|ue)chse|konserve)\b", re.IGNORECASE)
_FROM_THE_CAN = "aus der Dose"
_CAN_IN_AMOUNT_RE = re.compile(r"(?:dosen?|konserven?|b(?:ü|ue)chsen?)\b", re.IGNORECASE)
_NEXT_JOINED_RE = re.compile(r"\s+(?:und|oder)\s+", re.IGNORECASE)
# Another food follows "und". Behind "mit" and "in" the fish may be in the can or beside it.
_NEXT_FOOD = frozenset({"und", "oder", "ohne", *_INSTEAD_OF})
_INGREDIENT_OF = frozenset({"in", *_TOGETHER_WITH})
# How much a pack holds is no food: "oder Füllmenge 400 g".
PACK_SIZE_RE = re.compile(r"(?:füllmenge|(?:abtropf|füll|netto|brutto)gewicht)\W*")


def alternative_name(text: str, name_of: Callable[[str], str]) -> str | None:
    """The canonical name of the food behind "oder", or None when *text* names no food.

    None for "mehr", "1 Prise mehr", "nach Belieben", for the same food in another state
    ("getrocknet", "TK") and for a choice of its own or a sentence.
    """
    text = without_opening(_SPACED_FRACTION_RE.sub("/", text.strip()))
    text = with_number(text)
    text = _with_can_of_fish(text) or _without_half_read_amount(text)
    words = text.lower().split()
    if not words or words[0] in NOT_A_FOOD or PACK_SIZE_RE.fullmatch(words[0]):
        return None
    name = name_of(text)
    # "200 g andere Nudeln" is as open as "andere Nudeln", and "Hafer-" is half a word.
    if not name or name.split()[0] in NOT_A_FOOD - _HOW_RIPE or name.endswith("-"):
        return None
    if says_no_food(name):
        return None
    if UNREAD_OPENING_RE.fullmatch(name):
        return name
    # "Gemüse-/Hühnerbrühe" and "Gemüse- und Hühnerbrühe" are one alternative of two foods: each
    # must be a food.
    names = [name] if " oder " in text else named_foods(name)
    if all(names_one_food(n) for n in names) or _is_described_food(text, name):
        return name
    return None


def with_counted_packs(text: str) -> str:
    """ "oder eine kleine Dose Mais" as "oder 1 Dose Mais", which every rule on packs reads."""
    return _CHOSEN_PACK_RE.sub(lambda pack: with_number(f"{pack['count']} ").strip(), text)


def food_behind_amount(text: str) -> str | None:
    """ "etwa 80 ml Öl" and "zwei Esslöffel Öl" as "Öl".

    None without an amount in front, when the amount is not read completely, when no food
    follows ("etwas mehr"), and when a can may hold the fish named later ("Butter mit Lachs").
    """
    readable = without_rough_amount(with_number(text.strip()))
    readable = _AMOUNT_AGAIN_RE.sub(r"\g<amount> ", readable, count=1)
    whole = _with_can_of_fish(readable)
    if whole is None:
        return None
    food = take_amount(with_capital_unit(whole))[2]
    amount = whole.removesuffix(food)
    # "405er Mehl" and "100 g/Person Tofu" go on right behind the number or the unit.
    is_whole = food[:1].isalpha() and (not amount or amount.endswith(" "))
    if food == text.strip() or not is_whole or _MORE_AMOUNT_RE.match(food):
        return None
    return None if food.lower().split()[0] in NOT_A_FOOD - _HOW_RIPE else food


def shares_can_with_fish(text: str, after: str) -> bool:
    """Whether the can of *text* may also hold the fish behind it: "eine Dose Mais bzw. Lachs".

    Not when *after* has an amount of its own ("eine Dose Mais bzw. 100 g Lachs") or when the can
    already goes with a fish ("eine Dose Forelle bzw. Lachs").
    """
    return (
        _CAN_IN_AMOUNT_RE.search(text) is not None
        and not any(map(names_fish, _WORD_RE.findall(text.lower())))
        and re.search(_NUMBER, after) is None
        and any(map(names_fish, _WORD_RE.findall(after.lower())))
    )


def _with_can_of_fish(text: str) -> str | None:
    """*text* without a half-read amount, "2 Dosen à 150 g Lachs" as "150 g Lachs aus der Dose".

    The list rates canned fish stricter than fresh fish, and the name loses its amount. None when
    it stays open whether the fish is in the can ("1 Dose Butter mit Lachs").
    """
    readable = _without_half_read_amount(text)
    food = take_amount(with_capital_unit(readable))[2]
    # The can of the next food ("Lachs und eine Dose Mais") says nothing about this one.
    own = _NEXT_JOINED_RE.split(food, maxsplit=1)[0]
    if not _CAN_IN_AMOUNT_RE.search(text.removesuffix(food)) or _CAN_RE.search(own):
        return readable
    is_first = True
    for word in _WORD_RE.finditer(food):
        said = word[0].lower()
        if said in _NEXT_FOOD:
            break
        if said in _INGREDIENT_OF:
            is_first = False
        elif names_fish(said):
            if not is_first:
                return None
            end = _end_of_name(food, word.end())
            return f"{readable.removesuffix(food)}{food[:end]} {_FROM_THE_CAN}{food[end:]}"
    return readable


def _end_of_name(text: str, fish_end: int) -> int:
    """Behind the whole name the fish belongs to, without the words that describe it.

    "Loup de Mer" and "Aal Sauce" are only known as a whole, "Lachs gewürfelt" by its first word.
    """
    stop = _NAME_END_RE.search(text, fish_end)
    end = stop.start() if stop else len(text.rstrip())
    while (last := text.rfind(" ", fish_end, end)) >= 0 and only_describes(text[last:end]):
        end = last
    return end


def with_number(text: str) -> str:
    """ "eine halbe Dose Mais" as "1/2 Dose Mais"."""
    for worded, number in _WORDED_AMOUNTS:
        if said := worded.match(text):
            return number + text[said.end() :]
    return text


def _without_half_read_amount(text: str) -> str:
    amount = _AMOUNT_IN_FRONT_RE.match(text)
    return text[amount.end() :] if amount else text


def _is_described_food(text: str, name: str) -> bool:
    """Whether a longer *name* is one food with words about it: "fein gehackte getrocknete
    tomaten", "kichererbsen aus der dose", not "reste vom vortag verwenden"."""
    food, *behind = _BEHIND_FOOD_RE.split(name, maxsplit=1)
    words = food.split()
    while len(words) > 1 and only_describes(words[0]):
        words = words[1:]
    # "fertig gekocht aus dem Beutel" is the food in front, only bought another way.
    if not names_one_food(" ".join(words)) or only_describes(words[-1]):
        return False
    if not behind:
        return True
    in_front = _INNER_BRACKET_RE.sub("", text).split(",")[0].split()
    if not in_front:
        return False
    last = in_front[-1]
    said = behind[0].removeprefix(f"{_FROM_THE_CAN.lower()} ")
    return len(said.split()) <= _MAX_WORDS_BEHIND and (
        _CAPITAL_RE.match(last) is not None
        or PACK_OR_MEDIUM_RE.fullmatch(last) is not None
        or (_CAPITAL_RE.search(text) is None and department_of(words[-1]) != OTHER)
    )
