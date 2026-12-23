"""Joining words read as "und": "Fett + Paniermehl", "Tomaten sowie Gurken", "Salz u. Pfeffer".

The knowledge base rates every food of an "und" line. Joined any other way the line was one
unknown name, rated by its last word alone, so the tomatoes of "Tomaten + Kartoffeln" were lost.
"""

from __future__ import annotations

import re

from daolicious_ingest.amount_and_unit import take_amount

_AND = " und "

# "u. a." and "u. U." are abbreviations of their own. Without spaces only a plus between two
# words joins foods, not the one of a name like "B12+D3". A capital "Plus" is part of a product
# name ("Becel Plus Margarine").
_JOINER_RE = re.compile(
    r"(?:(?<=[^\W_])|(?<=[-).%]))"
    r"(?:(?P<and>\s+(?:und|&)\s+)"
    r"|\s+(?:\+|(?-i:plus)|sowie|u)\s+|(?<!\bu\.)\s+u\.(?!\s*[a-zäöü]\.)\s*"
    r"|(?<=[^\W\d_]{3})\+(?=[^\W\d_]{3}))",
    re.IGNORECASE,
)

# "Saft + Schale von 1 Zitrone": two parts of one fruit, which the last word names.
_FRUIT_PART = r"(?:Saft|Schale|Abrieb|Zesten?|Fruchtfleisch)"
_ENDS_WITH_FRUIT_PART_RE = re.compile(rf"(?:^|\s){_FRUIT_PART}$", re.IGNORECASE)
_FRUIT_PART_OF_RE = re.compile(
    rf"(?:\w+e\s+)?{_FRUIT_PART}\s+(?:von|vom|einer|eines|der|des)\s", re.IGNORECASE
)

# "etwas mehr", "noch etwas", "extra": an amount in words, when no food follows it.
_VAGUE_RE = re.compile(
    r"^(?:(?:etwas|noch|ein\s+wenig|ein\s+bisschen|mehr|extra)(?=[\s,(]|$)\s*)+", re.IGNORECASE
)
_PURPOSE = r"(?:für|fuer|fürs|fuers|zum|zur)\s"
# Nothing, a purpose or a state: the amount in front belongs to the food before it.
_NO_FOOD_RE = re.compile(
    rf"(?P<said>(?:\((?:{_PURPOSE}[^()]*|[^()A-ZÄÖÜ]*)\)\s*)?(?:(?i:{_PURPOSE})[^,]*)?)(?:,\s*(?P<behind>.*))?"
)
_PURPOSE_AT_END_RE = re.compile(rf"\s+(?:{_PURPOSE}|nach\s)[^,]*$", re.IGNORECASE)
# What a purpose goes on with: "für Form und Blech", "zum Braten und Frittieren". Only words that
# name no food: a "Nudelpfanne" or "Nieren" behind it must not get lost, so a "Braten" behind any
# other joiner than "und" is the roast.
_ALSO_FOR_RE = re.compile(
    rf"{_PURPOSE}[^,]*|(?:(?:die|das|den|dem)\s+)?"
    r"(?:\w*(?:form|formen|förmchen|blech|bleche|arbeitsfläche)|(?:brat)?pfanne|bedarf|belieben)",
    re.IGNORECASE,
)
_ALSO_TO_RE = re.compile(
    r"braten|backen|kochen|kneten|servieren|frittieren|garnieren|verzieren|dekorieren"
    r"|marinieren|panieren|(?:aus|ein|be)(?:fetten|pinseln|rollen|stäuben|streichen|streuen|träufeln)",
    re.IGNORECASE,
)
_NOUN_AHEAD_RE = re.compile(
    r"(?!(?:in|im|mit|ohne|aus|auf|von|vom|bei)\s)(?:\d[\d.,/]*\s*)?(?:\w+\s+){0,2}[A-ZÄÖÜ]"
)


def joined_with_und(text: str) -> str:
    """Write every joining word between two foods of *text* as "und".

    A later food loses its amount and unit ("Butter + 20 g Zucker"), and more of the food in
    front ("Butter + 1 TL für die Form") goes, because neither is a name the lists know.
    """
    foods, joiners = _split(text)
    has_capitals = text != text.lower()
    joined = foods[0]
    # A state behind a dropped amount: a comma in front of it would cut off the next food.
    state = ""
    in_purpose = False
    for joiner, food in zip(joiners, foods[1:], strict=True):
        goes_on = _goes_on_with_purpose(food, by_und=joiner is not None)
        if in_purpose and goes_on:
            continue
        if joiner is None and not goes_on:
            joined = _PURPOSE_AT_END_RE.sub("", joined)

        rest = _without_amount(food)
        more = None if rest is None else _NO_FOOD_RE.fullmatch(rest)
        in_purpose = bool(more and more["said"])
        behind = more["behind"] if more else None
        if more and behind and has_capitals and not _NOUN_AHEAD_RE.match(behind):
            state = f"{state} {behind}"
        elif not more or behind:
            joined += state + (joiner or _AND) + (behind or rest or food)
            state = ""
    return f"{joined},{state}" if state else joined


def _goes_on_with_purpose(food: str, *, by_und: bool) -> bool:
    return bool(_ALSO_FOR_RE.fullmatch(food) or (by_und and _ALSO_TO_RE.fullmatch(food)))


def _split(text: str) -> tuple[list[str], list[str | None]]:
    """The pieces of *text* outside brackets, and each joiner: "und" as written, else None."""
    pieces: list[str] = []
    joiners: list[str | None] = []
    start = 0
    for match in _JOINER_RE.finditer(text):
        before = text[: match.start()]
        if before.count("(") > before.count(")"):
            continue
        written_and = match["and"]
        ahead = take_amount(text[match.end() :])[2]
        if (
            not written_and
            and _ENDS_WITH_FRUIT_PART_RE.search(before)
            and _FRUIT_PART_OF_RE.match(ahead)
        ):
            continue
        pieces.append(text[start : match.start()])
        joiners.append(written_and)
        start = match.end()
    return [*pieces, text[start:]], joiners


def _without_amount(food: str) -> str | None:
    """*food* without the amount in front, or None when it has none or only counts ("2 Eier")."""
    food = food.strip()
    amount, unit, rest = take_amount(food)
    if amount is None:
        unit, rest = None, food
    elif food.removesuffix(rest).rstrip().endswith(","):
        rest = f", {rest}"  # "1 EL, geschmolzen"
    without = _VAGUE_RE.sub("", rest)
    if _NO_FOOD_RE.fullmatch(without):
        return without
    if without.startswith("("):  # what the amount is of: "1 EL (Rotwein)"
        without = without.replace("(", "", 1).replace(")", "", 1)
    return without if unit else None
