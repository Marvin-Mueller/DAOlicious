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
from typing import NamedTuple

from daolicious_ingest.amount_and_unit import take_amount
from daolicious_ingest.comma_lists import SHARE_NOTE, is_lactose_free_note, lactose_free_food
from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.open_exclusions import AND, COMMA, is_and, join_word
from daolicious_ingest.prepared_states import HOW, drop_trailing_state
from daolicious_ingest.spellings import form_in_front

# "u. a." and "u. U." are abbreviations of their own. Without spaces only a plus between two
# words joins foods, not the one of a name like "B12+D3". A capital "Plus" is part of a product
# name ("Becel Plus Margarine").
_JOINER_RE = re.compile(
    r"(?:(?<=[^\W_])|(?<=[-).%]))"
    r"(?:\s+(?:und|&)\s+"
    r"|\s+(?:\+|(?-i:plus)|sowie|u)\s+|(?<!\bu\.)\s+u\.(?!\s*[a-zäöü]\.)\s*"
    r"|(?<=[^\W\d_]{3})\+(?=[^\W\d_]{3}))",
    re.IGNORECASE,
)
# Outside brackets, and not the decimal comma of "1,5 dl".
_COMMA_RE = re.compile(r"(?:(?<!\d),|,(?!\d)|;)(?![^()]*\))")
_BRACKET_IN_FRONT_RE = re.compile(r"\(([^()]*)\)\s*")
# "(oder Rotwein)" names another food, wherever on the piece it stands.
_OR = r"(?:\b(?:oder|bzw\.?|beziehungsweise|alternativ|od\.?)(?:\s*:\s*|\s+)|od\.)"
_OR_BRACKET_RE = re.compile(rf"\(\s*{_OR}[^()]*\)", re.IGNORECASE)
_OR_IN_FRONT_RE = re.compile(rf"^{_OR}\s*", re.IGNORECASE)
# Left behind when "nach Belieben Eier" goes from "Mais oder nach Belieben Eier".
_DANGLING_OR_RE = re.compile(
    r"(?:^|\s+)(?:oder|bzw\.?|beziehungsweise|alternativ|od\.?)\s*:?$", re.I
)
_OR_RE = re.compile(rf"(?:^|[\s,])(?:{_OR}|z\.\s*b\.\s*:?)\s*", re.IGNORECASE)

# "Saft + Schale von 1 Zitrone": two parts of one fruit, which the last word names.
_FRUIT_PART = r"(?:Saft|Schale|Abrieb|Zesten?|Fruchtfleisch)"
_ENDS_WITH_FRUIT_PART_RE = re.compile(rf"(?:^|\s){_FRUIT_PART}$", re.IGNORECASE)
_FRUIT_PART_OF_RE = re.compile(
    rf"(?:\w+e\s+)?{_FRUIT_PART}\s+(?:(?:von|vom|einer|eines|der|des)\s|[\d½¼¾⅓⅔])",
    re.IGNORECASE,
)
# "1 Zitrone, abgeriebene Schale + Saft": behind the fruit its parts are no foods of their own.
# Only fruit whose juice or peel recipes ask for, so "Karotten + Saft" keeps the unknown juice.
_FRUIT_RE = re.compile(
    r"(?:zitrone|limette|orange|mandarine|[ck]lementine|grapefruit|pomelo|yuzu|granatapfel"
    rf"|passionsfrucht|ananas)n?(?:\s*{_FRUIT_PART})?(?![^\W_])",
    re.IGNORECASE,
)
_LONE_FRUIT_PART_RE = re.compile(
    rf"(?:(?:nur|etwas|fein|[a-zäöüß]+(?:e|er|es|en))\s+)*{_FRUIT_PART}"
    r"(?:\s+(?:davon|(?:fein\s+)?(?:ab)?gerieben|ausgepresst))?",
    re.IGNORECASE,
)

_WEIGHT = r"(?:(?:abtropf|netto|füll)?gewicht|einwaage|füllmenge)"
# What a bracket or a comma says of a pack or kind: "TK-Ware", "45 % Fett i. Tr.".
_PACK_NOTE_RE = re.compile(
    rf"(?:(?:tk|tiefkühl)-?(?:ware|kost|produkte?)|vom\s+vortag|{SHARE_NOTE}|{_WEIGHT})",
    re.IGNORECASE,
)
# "(à 400 g)", "(Abtropfgewicht: 240 g)": a size only when nothing follows its amount, because
# "(je 2 Eier)" names a food.
_SIZE_IN_FRONT_RE = re.compile(
    r"(?:(?:à|a|je|zu|entspricht|total|insgesamt|netto|brutto)(?![^\W\d_])"
    rf"|{_WEIGHT}\b)\s*:?\s*(?:von\s+)?",
    re.IGNORECASE,
)
_MEASURE_RE = re.compile(
    r"(?:gramm|kilo(?:gramm)?|milliliter|mm|port(?:ion(?:en)?|\.)|personen)", re.I
)
# "Typ 405", "Grösse M", "Sorte Charlotte": a code or a listed potato or apple, because any other
# word may be a food ("Eis, Sorte Pistazie").
_KIND_RE = re.compile(
    r"(?:gr(?:ö|oe)(?:ss|ß)e|sorte|klasse|typ)\s+"
    r"(?:[a-z]{0,2}-?\d+[a-z]{0,2}|[a-z]|[smlx]+(?:-[smlx]+)?|i{2,3}"
    r"|agria|annabelle|bintje|charlotte|laura|linda|nicola|sieglinde"
    r"|boskoop|braeburn|elstar|jonagold)",
    re.IGNORECASE,
)

# "etwas mehr", "noch etwas", "extra": an amount in words, when no food follows it.
_VAGUE_RE = re.compile(
    r"^(?:(?:evtl\.?|eventuell|ggf\.?|etwas|noch|ein\s+wenig|ein\s+bisschen|mehr|extra)(?=[\s,(]|$)\s*)+",
    re.IGNORECASE,
)
# One word only ("für die Form", "zum Bestreichen der Brote"): what follows may be a food. Never
# inside a word: "dafür Sesam" is sesame.
_PURPOSE_RE = re.compile(
    r"(?<![\w-])(?:(?:für|fuer)(?:\s+(?:die|das|den|dem|eine|einen|ein))?|fürs|fuers|zum|zur|(?:je\s+)?nach)"
    r"\s+\w[\w-]*(?:\s+(?:der|des)\s+\w[\w-]*)?",
    re.IGNORECASE,
)
_PURPOSE_AT_END_RE = re.compile(
    r"(?![^()]*\))\s+(?:für|fuer|fürs|fuers|zum|zur|nach)\s.*$", re.IGNORECASE
)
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
    r"|ungesalzen|(?:ab)?gespült|selbstgemacht|braun|daumengross|daumengroß|zerbröckelt|zerkrümelt|hartgekocht|heiss|heiß|trocken|mild|scharf|reif|cremig"
    r"|(?:un)?gesüsst|(?:un)?gesüßt"
    r"|nur\s+(?:(?:die|das|der|den)\s+)?(?:blätter|blättchen|blattspitzen|stiele|nadeln|grün|weisse|weiße)"
    r"|in\s+(?:\w+\s+)?(?:flocken|scheiben|würfeln?|stücken?|streifen|ringen?|stiften?"
    r"|röllchen|rädchen|scheibchen|würfelchen|schnitzen?|spalten|julienne)"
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
# Unlisted words of the same kind ("Lachs, kaltgeräuchert") stay in the name and leave a gap.
_PRESERVED_RE = re.compile(
    r"räucher|raeucher|trockne|dörr|doerr|schwefel|gereift|ferment|gegoren|vergoren|salz|sauer|säuer|marinier|beizt|pökel"
    r"|eingelegt|eingemacht|konserv",
    re.IGNORECASE,
)
_SMOKED_OR_PICKLED_RE = re.compile(r"räucher|marinier|eingelegt|gereift|gedörrt", re.IGNORECASE)
# "geräucherten" is a kind of the food next to it, "Sauerkraut" and "Salzzitronen" are foods.
_PRESERVED_KIND_RE = re.compile(
    r"(?:kalt|heiss|heiß|luft|sonnen)?(?:ge(?:räucher|trockne|salze|reif|dörr|pökel|beiz)|marinier"
    r"|ferment|einge(?:leg|mach))[a-zäöüß]*e[nrsm]?"
)
_EITHER_RE = re.compile(r"\s+oder\s+", re.IGNORECASE)  # "tiefgekühlt oder frisch"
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
    #: Whether it ends in a comma note, which "und" can go on with: "geputzt und gewürfelt".
    ends_with_note: bool = False


class _Joined(NamedTuple):
    joiner: str
    food: str
    has_amount: bool


def joined_with_und(text: str) -> str:
    """Write every joining word between two foods of *text* as "und".

    A later food loses its amount and unit ("Butter + 20 g Zucker"), and more of the food in
    front ("Butter + 1 TL für die Form") goes, because neither is a name the lists know. A plain
    "und" line without such an amount stays as it is.
    """
    pieces, joiners = _split(text)
    has_capitals = text != text.lower()
    read: list[_Piece] = []
    food_in_front = ""
    for before, piece in pairwise(["", *pieces]):
        if read and read[-1].ends_with_note and _is_note(piece, has_capitals=has_capitals):
            read.append(_Piece(ends_with_note=True))
            continue
        what = _read(piece, in_front=before, food_in_front=food_in_front, has_capitals=has_capitals)
        food_in_front = what.foods[-1] if what.foods else food_in_front
        read.append(what)
    has_amount = [False, *(_loses_amount(piece, before) for before, piece in pairwise(pieces))]
    if all(map(is_and, joiners)) and not any(has_amount):
        return text

    foods: list[_Joined] = []
    states: dict[int, str] = {}
    in_purpose = False
    for joiner, piece, what, own in zip([AND, *joiners], pieces, read, has_amount, strict=True):
        if in_purpose and _goes_on_with_purpose(piece, by_und=is_and(joiner)):
            continue
        in_purpose = what.has_purpose
        in_front = [joiner, *(COMMA for _ in what.foods)]
        foods += [_Joined(j, food, own) for j, food in zip(in_front, what.foods, strict=False)]
        if what.state and foods:
            states[len(foods) - 1] = what.state
    return _written(foods, states) or text


def _written(foods: list[_Joined], states: dict[int, str]) -> str:
    joined = ""
    for i, (joiner, food, has_amount) in enumerate(foods):
        # Read like the same food on a line of its own: a listed form ("Lachs, geräuchert") names
        # the food, any other state goes, because its comma would cut off the food behind it.
        stated = form_in_front(f"{food}, {states[i]}") if i in states else food
        written = food if stated.startswith(food) else stated
        named = _OR_IN_FRONT_RE.sub("", written)  # "zum Ablöschen, oder Rotwein"
        word = join_word(joined, joiner, has_amount=has_amount) if named == written else " oder "
        joined += word + named if joined else named
    return joined


def _goes_on_with_purpose(piece: str, *, by_und: bool) -> bool:
    piece = piece.strip()
    return bool(_ALSO_FOR_RE.fullmatch(piece) or (by_und and _ALSO_TO_RE.fullmatch(piece)))


def _split(text: str) -> tuple[list[str], list[str]]:
    """The pieces of *text* outside brackets, and each joiner as written."""
    pieces: list[str] = []
    joiners: list[str] = []
    start = 0
    for match in _JOINER_RE.finditer(text):
        before = text[: match.start()]
        if before.count("(") > before.count(")"):
            continue
        ahead = take_amount(text[match.end() :])[2]
        if (
            not is_and(match[0])
            and _ENDS_WITH_FRUIT_PART_RE.search(before)
            and _FRUIT_PART_OF_RE.match(ahead)
        ):
            continue
        pieces.append(text[start : match.start()])
        joiners.append(match[0])
        start = match.end()
    return [*pieces, text[start:]], joiners


def _loses_amount(piece: str, in_front: str) -> bool:
    return _without_amount(_COMMA_RE.split(piece)[0], in_front) is not None


def _read(piece: str, *, in_front: str, food_in_front: str, has_capitals: bool) -> _Piece:
    """The foods of *piece*, which its commas separate, and what it says of them."""
    is_first = not in_front
    parts = [part.strip() for part in _COMMA_RE.split(piece)]
    what = _Piece()
    for i, part in enumerate(parts):
        what.ends_with_note = i > 0
        bare = None if is_first and i == 0 else _without_amount(part, in_front)
        named = what.foods[-1] if what.foods else food_in_front
        if _is_part_of(named, part) or (i > 0 and is_size(part)):
            continue
        if i > 0 and what.foods and is_lactose_free_note(part):
            what.foods[-1] = lactose_free_food(f"{what.foods[-1]} ({part})")
            continue
        if i > 0 and bare is None and has_capitals and only_says_how(part):
            continue
        if i == 0 and bare is None and not _PURPOSE_RE.match(part):
            food = part  # the food itself, "gehackt" too: "Tomaten gewaschen u. gehackt"
        else:
            food = _food_of(part if bare is None else bare, what)
            if bare and _TIN_RE.match(part) and _is_meat_or_fish(food):
                food = f"Dose {food}"
        if food and _is_adjective(food) and _NOUN_RE.search("".join(parts[i + 1 : i + 2])):
            continue  # "gesalzene, geröstete Pistazien"
        if stripped := _DANGLING_OR_RE.sub("", _PURPOSE_AT_END_RE.sub(_or_brackets, food)):
            what.has_purpose |= stripped != food
            food = stripped if bare is None else _with_plain_choices(stripped)
            what.foods.append(lactose_free_food(food))
            what.ends_with_note = False
    return what


def without_purposes(text: str) -> str:
    """*text* with a comma for each purpose in it: "Öl zum Braten oder Rotwein"."""
    return _PURPOSE_RE.sub(" , ", text)


def is_size(text: str) -> bool:
    """Whether *text* only says how much a pack holds or its kind: "Abtropfgewicht 240 g"."""
    text = text.strip()
    if _PACK_NOTE_RE.fullmatch(text) or _KIND_RE.fullmatch(text):
        return True
    opening = _SIZE_IN_FRONT_RE.match(text)
    if not opening:
        return False
    amount, _, rest = take_amount(text[opening.end() :])
    # "à 4 scheiben": a unit typed small is one by its capital.
    is_measure = _MEASURE_RE.fullmatch(rest) or take_amount(f"1 {rest.capitalize()}")[2] == ""
    return amount is not None and bool(is_measure)


def names_fruit(name: str) -> bool:
    """Whether *name* has a fruit whose juice or peel is no food of its own."""
    return bool(_FRUIT_RE.search(name))


def _is_part_of(food: str, text: str) -> bool:
    if not _FRUIT_RE.search(food):
        return False
    text = re.sub(r"^\s*davon\s+", "", text, flags=re.IGNORECASE)
    return bool(_LONE_FRUIT_PART_RE.fullmatch(take_amount(text)[2]))


def _is_note(piece: str, *, has_capitals: bool) -> bool:
    piece = piece.strip()
    return keeps_the_food(piece) or (has_capitals and only_says_how(piece))


def only_says_how(part: str) -> bool:
    """Whether *part*, behind a comma of a line with capitals, only says how the food is.

    German writes a food with a capital, so a participle typed small ("leicht gebräunt") names
    none. Any other small word may be a food after all ("Mais, tomaten"), and a word that can
    make another food of it ("kaltgeräuchert") is no mere description.
    """
    return bool(
        only_describes(part)
        and not _OTHER_FOOD_RE.fullmatch(part)
        and not _PRESERVED_RE.search(part)
        and department_of(part) == OTHER
    )


def _is_meat_or_fish(food: str) -> bool:
    return department_of(_OR_BRACKET_RE.sub("", food).strip()) == _MEAT_AND_FISH


def _or_brackets(dropped: re.Match[str]) -> str:
    return "".join(f" {bracket[0]}" for bracket in _OR_BRACKET_RE.finditer(dropped[0]))


def _with_plain_choices(food: str) -> str:
    """*food* with the brackets behind it as the parser reads them: "(od. etwas Rotwein)"."""
    choices = [
        choice
        for bracket in _OR_BRACKET_RE.findall(food)
        for other in _OR_RE.split(bracket.strip("()"))
        if (choice := _other_food(other, _Piece()))
    ]
    return _with_choices(_OR_BRACKET_RE.sub("", food).strip(), choices) if choices else food


def _with_choices(food: str, choices: list[str]) -> str:
    """*food* with each other choice in a bracket behind it, where the parser reads them.

    "100 g (oder geräucherten) Lachs" is a choice of two kinds, and only one keeps for long.
    """
    named = [
        f"{choice} {food}" if _PRESERVED_KIND_RE.fullmatch(choice) else choice for choice in choices
    ]
    return " ".join([food, *(f"(oder {choice})" for choice in named)])


def _food_of(text: str, what: _Piece) -> str:
    """The food *text* names, or "" when it is only a purpose, a state or an amount.

    A purpose or a state that changes the food is noted in *what*.
    """
    text = text.strip()
    if bracket := _BRACKET_IN_FRONT_RE.match(text):
        # The size of a pack in front of the food ("1 Dose (400 g, abgetropft) Mais"), else what
        # the amount is of ("1 EL (Rotwein)"). Another choice of food goes behind the food, where
        # it is read as one: "1 EL (20 g oder Rotwein) Wasser" is "Wasser (oder Rotwein)".
        size, *others = _OR_RE.split(bracket[1])
        choices = [food for other in others if (food := _other_food(other, what))]
        inside = [_food_of(part, what) for part in _COMMA_RE.split(size)]
        food = _food_of(text[bracket.end() :], what)
        if food:
            # What is no size is another food: "1 Glas (Rotwein) Essig".
            choices = [one for one in inside if one and not _is_no_food(one)] + choices
            return _with_choices(food, choices)
        return AND.join(filter(None, [*inside, *choices]))
    if purpose := _PURPOSE_RE.match(text):
        what.has_purpose = True
        return _food_of(text[purpose.end() :].lstrip(" :"), what)  # "Für die Sauce: Tomaten"
    if not text or _ALSO_FOR_RE.fullmatch(text) or keeps_the_food(text):
        return ""
    if _OTHER_FOOD_RE.fullmatch(text):
        what.state = ", ".join(filter(None, [what.state, text]))
        return ""
    bare = _without_amount(text, "")
    return text if bare is None or bare == text else _food_of(bare, what)


def _other_food(text: str, what: _Piece) -> str:
    """The food behind "oder" in a bracket, or "" for "mehr", "2 EL" and "20 g frische"."""
    food = _VAGUE_RE.sub("", _food_of(text, what))
    return "" if _is_no_food(food) else food


def _is_adjective(text: str) -> bool:
    """Whether *text* is only listed words, and none that makes another food: "geräucherte"."""
    return only_describes(text.replace(",", " ")) and not _SMOKED_OR_PICKLED_RE.search(text)


def _is_no_food(text: str) -> bool:
    text = take_amount(text)[2]
    is_plain_adjective = _is_adjective(text) and not _PRESERVED_RE.search(text)
    return not text or is_plain_adjective or is_size(text)


def keeps_the_food(state: str) -> bool:
    """Whether *state* is a listed one that leaves every food what it is."""
    # Any food does: of the states that hang on the food, none is dropped behind an unlisted one.
    return all(
        _SAME_FOOD_RE.fullmatch(one) or drop_trailing_state(f"x {one}") == "x"
        for one in _EITHER_RE.split(state)
    )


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
