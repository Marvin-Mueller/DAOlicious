"""Joining words read as "und": "Fett + Paniermehl", "Tomaten sowie Gurken", "Salz u. Pfeffer".

The knowledge base rates every food of an "und" line. Joined any other way the line was one
unknown name, rated by its last word alone, so the tomatoes of "Tomaten + Kartoffeln" were lost.

A later food loses its amount ("Butter + 20 g Zucker"), and with it the gap that amount left in
the rating. So nothing else may go silently: only a listed state, purpose or amount is dropped,
any other text stays in the name, where the knowledge base rates it or shows a gap.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field
from itertools import pairwise

from daolicious_ingest.amount_and_unit import take_amount
from daolicious_ingest.departments import department_of
from daolicious_ingest.prepared_states import HOW, drop_trailing_state
from daolicious_ingest.spellings import form_in_front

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
# Outside brackets, and not the decimal comma of "1,5 dl".
_COMMA_RE = re.compile(r"(?:(?<!\d),|,(?!\d))(?![^()]*\))")
_BRACKET_IN_FRONT_RE = re.compile(r"\(([^()]*)\)\s*")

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
# One word only ("für die Form", "zum Bestreichen der Brote"): what follows may be a food.
_PURPOSE_RE = re.compile(
    r"(?:(?:für|fuer)(?:\s+(?:die|das|den|dem|eine|einen|ein))?|fürs|fuers|zum|zur|nach)"
    r"\s+\w[\w-]*(?:\s+(?:der|des)\s+\w[\w-]*)?",
    re.IGNORECASE,
)
_PURPOSE_AT_END_RE = re.compile(r"\s+(?:für|fuer|fürs|fuers|zum|zur|nach)\s.*$", re.IGNORECASE)
# What a purpose goes on with: "für Form und Blech", "zum Braten und Frittieren". Only words that
# name no food: a "Nudelpfanne" or "Nieren" behind it must not get lost, so a "Braten" behind any
# other joiner than "und" is the roast.
_ALSO_FOR_RE = re.compile(
    r"(?:(?:die|das|den|dem)\s+)?"
    r"(?:\w*(?:form|formen|förmchen|blech|bleche|arbeitsfläche)|(?:brat)?pfanne|bedarf|belieben)",
    re.IGNORECASE,
)
_ALSO_TO_RE = re.compile(
    r"braten|backen|kochen|kneten|servieren|frittieren|garnieren|verzieren|dekorieren"
    r"|marinieren|panieren|rösten|dünsten|grillen|würzen|abschmecken"
    r"|(?:an|aus)(?:braten|backen|rösten|dünsten)"
    r"|(?:aus|ein|be)(?:fetten|pinseln|rollen|stäuben|streichen|streuen|träufeln)",
    re.IGNORECASE,
)

# States that leave every food what it is, next to those of ``drop_trailing_state``.
_SAME_FOOD_RE = re.compile(
    rf"{HOW}(?:geschmolzen|zerlassen|weich|kalt|warm|lauwarm|handwarm|flüssig|(?:ab)?gekühlt"
    r"|abgegossen|aufgetaut|gesiebt|passiert|püriert|gezupft|zerkleinert|zerpflückt|verlesen"
    r"|in\s+(?:\w+\s+)?(?:scheiben|würfeln?|stücken?|streifen|ringen?|stiften?)"
    r"|(?:mit|ohne)\s+(?:haut|schale|kerne?)|aus\s+der\s+mühle|bei\s+(?:zimmer|raum)temperatur"
    r"|frisch|roh|tiefgekühlt|gefroren|tk|optional|laktosefrei|glutenfrei|vegan|vegetarisch|bio)",
    re.IGNORECASE,
)
# States that can make another food of it ("Lachs, geräuchert").
_OTHER_FOOD_RE = re.compile(
    rf"{HOW}(?:geräuchert|getrocknet|eingelegt|mariniert|gepökelt|gesalzen|gekocht|gegart|gebraten"
    r"|geröstet|gehackt|gemahlen|gepresst)",
    re.IGNORECASE,
)
_ADJECTIVES_RE = re.compile(rf"(?:{HOW}[a-zäöüß]+(?:e|en|er|es|em)(?:\s+|$))+")
_LONE_ADJECTIVE_RE = re.compile(r"[a-zäöüß]+(?:e|en|er|es)")
_NOUN_RE = re.compile(r"(?<!\w)[A-ZÄÖÜ]")
# Tinned fish has a histamine entry of its own, found by the word "Dose".
_TIN_RE = re.compile(r"[^(]*?\bdosen?\b", re.IGNORECASE)
_MEAT_AND_FISH = "meat-fish"


@dataclass
class _Piece:
    """What one piece between two joining words names."""

    foods: list[str] = field(default_factory=list)
    #: A state that changes the last food, or the food in front of the piece when it names none.
    state: str = ""
    has_purpose: bool = False


def joined_with_und(text: str) -> str:
    """Write every joining word between two foods of *text* as "und".

    A later food loses its amount and unit ("Butter + 20 g Zucker"), and more of the food in
    front ("Butter + 1 TL für die Form") goes, because neither is a name the lists know. A plain
    "und" line without such an amount stays as it is.
    """
    pieces, joiners = _split(text)
    read = [_read(pieces[0], in_front="", is_first=True)]
    for before, piece in pairwise(pieces):
        read.append(_read(piece, in_front=before, is_first=False))
    if all(joiners) and not any(_loses_amount(piece, before) for before, piece in pairwise(pieces)):
        return text

    foods: list[tuple[str, str]] = []  # each with the joiner in front of it
    states: dict[int, str] = {}
    in_purpose = False
    for joiner, piece, what in zip([_AND, *joiners], pieces, read, strict=True):
        if in_purpose and _goes_on_with_purpose(piece, by_und=joiner is not None):
            continue
        in_purpose = what.has_purpose
        foods += [(joiner or _AND if i == 0 else _AND, food) for i, food in enumerate(what.foods)]
        if what.state and foods:
            states[len(foods) - 1] = what.state
    return _written(foods, states) or text


def _written(foods: list[tuple[str, str]], states: dict[int, str]) -> str:
    joined = ""
    for i, (joiner, food) in enumerate(foods):
        # Read like the same food on a line of its own: a listed form ("Lachs, geräuchert") names
        # the food, any other state goes, because its comma would cut off the food behind it.
        stated = form_in_front(f"{food}, {states[i]}") if i in states else food
        joined += (joiner if joined else "") + (food if stated.startswith(food) else stated)
    return joined


def _goes_on_with_purpose(piece: str, *, by_und: bool) -> bool:
    piece = piece.strip()
    return bool(_ALSO_FOR_RE.fullmatch(piece) or (by_und and _ALSO_TO_RE.fullmatch(piece)))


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


def _loses_amount(piece: str, in_front: str) -> bool:
    return _without_amount(_COMMA_RE.split(piece)[0], in_front) is not None


def _read(piece: str, *, in_front: str, is_first: bool) -> _Piece:
    """The foods of *piece*, which its commas separate, and what it says of them."""
    parts = [part.strip() for part in _COMMA_RE.split(piece)]
    what = _Piece()
    for i, part in enumerate(parts):
        bare = None if is_first and i == 0 else _without_amount(part, in_front)
        if i == 0 and bare is None and not _PURPOSE_RE.match(part):
            food = part  # the food itself, "gehackt" too: "Tomaten gewaschen u. gehackt"
        else:
            food = _food_of(part if bare is None else bare, what)
            if bare and _TIN_RE.match(part) and department_of(food) == _MEAT_AND_FISH:
                food = f"Dose {food}"
        if _ADJECTIVES_RE.fullmatch(food) and _NOUN_RE.search("".join(parts[i + 1 : i + 2])):
            continue  # "gesalzene, geröstete Pistazien"
        if stripped := _PURPOSE_AT_END_RE.sub("", food):
            what.has_purpose |= stripped != food
            what.foods.append(stripped)
    return what


def _food_of(text: str, what: _Piece) -> str:
    """The food *text* names, or "" when it is only a purpose, a state or an amount.

    A purpose or a state that changes the food is noted in *what*.
    """
    text = text.strip()
    if bracket := _BRACKET_IN_FRONT_RE.match(text):
        # The size of a pack in front of the food ("1 Dose (400 g, abgetropft) Mais"), else what
        # the amount is of ("1 EL (Rotwein)").
        inside = [_food_of(part, what) for part in _COMMA_RE.split(bracket[1])]
        return _food_of(text[bracket.end() :], what) or _AND.join(filter(None, inside))
    if purpose := _PURPOSE_RE.match(text):
        what.has_purpose = True
        return _food_of(text[purpose.end() :], what)
    if not text or _ALSO_FOR_RE.fullmatch(text) or _keeps_the_food(text):
        return ""
    if _OTHER_FOOD_RE.fullmatch(text):
        what.state = ", ".join(filter(None, [what.state, text]))
        return ""
    bare = _without_amount(text, "")
    return text if bare is None or bare == text else _food_of(bare, what)


def _keeps_the_food(state: str) -> bool:
    # Any food does: of the states that hang on the food, none is dropped behind an unlisted one.
    return bool(_SAME_FOOD_RE.fullmatch(state)) or drop_trailing_state(f"x {state}") == "x"


def _without_amount(part: str, in_front: str) -> str | None:
    """*part* without the amount in front, or None when it has none or only counts ("2 Eier")."""
    part = part.strip()
    amount, unit, rest = take_amount(part)
    if amount is None:
        rest = part
    elif unit is None and rest[:1].islower():
        # A line typed without capitals: "1 dose mais".
        _, unit, small = take_amount(f"1 {rest[0].upper()}{rest[1:]}")
        rest = small if unit else rest
    without = _VAGUE_RE.sub("", rest)
    if amount is None and without == rest:
        return None
    # "1/2 rote + 1/2 gelbe Paprika": the colours share the noun, which a number would hide.
    shares_noun = amount is not None and _LONE_ADJECTIVE_RE.fullmatch(in_front.strip())
    is_of_bracket = _BRACKET_IN_FRONT_RE.fullmatch(without)  # "etwas (Rotwein)"
    drops = bool(amount is not None and unit) or shares_noun or is_of_bracket
    return without if drops or not _food_of(without, _Piece()) else None
