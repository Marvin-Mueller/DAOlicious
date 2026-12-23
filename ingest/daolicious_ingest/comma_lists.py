"""Lines that list several foods with commas: "Zwiebeln, Tomaten und Gurken", "Salz, Pfeffer".

A comma usually starts a note on the food in front of it ("Zwiebeln, fein gehackt", "Zitrone,
Saft"), and the name drops it. When a second food follows instead, dropping it would hide that
food from the histamine and lactose rating, so such a line is joined with "und" like "Zwiebeln
und Tomaten" and the knowledge base rates every food (sources.md, "joined lines").
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.either_or import (
    NOT_A_FOOD,
    STATE_WORDS,
    alternatives,
    named_foods,
    names_one_food,
)

_AND = " und "
_MIN_FOODS = 2

# Not the decimal comma of "1,5 dl".
_COMMA_RE = re.compile(r"\s*[,;](?:\s+|(?=[^\s\d]))")
# The last foods of the list. "oder" too: which of the foods it offers a choice of is open
# ("Salz, Pfeffer, Thymian oder Rosmarin"), and rating all of them is the safe reading.
_LAST_JOINER_RE = re.compile(r"(?:^|\s+)(?:und|sowie|plus|oder|bzw\.?|u\.|&|\+)\s+")
# German nouns: the piece names a thing, not only a state ("fein gehackt"). No unit ("2 EL") and
# no quoted hint ("siehe «Gewusst wie»").
_NOUN_RE = re.compile(r"(?<![\w«-])(?:[A-ZÄÖÜ][\w-]*[a-zäöüß]|[A-ZÄÖÜ]{3,})(?!\w)")
# In a line typed without capitals: "gesalzen" ends like the plural of a food, and is none.
# "gewürznelken" and "getreideflocken" only look like one.
_PARTICIPLE_RE = re.compile(
    r"(?:un)?ge(?!würz(?!t)|treide|müse|rsten|flügel|latine|bäck|lee)\w+(?:t|en)"
)

# A piece that opens with one of these says something of the food in front of it:
# "Hackfleisch, vom Rind", "Joghurt, ohne Zucker", "Kartoffeln, Sorte Charlotte".
_NOTE_START_WORDS = """
    ab alternativ als am an auf aus bei bis bzw ca circa davon dazu ersatzweise eventuell evtl für
    fuer gemischt grösse größe im in inkl inklusive je klasse marke max min mind nur oder pro
    qualität sorte statt typ vom von vor wenn wie z
"""
_NOTE_STARTS = (NOT_A_FOOD - {"etwas"}) | frozenset(_NOTE_START_WORDS.split())
# These say how much or whether at all, and a food may follow: "ca. 200 g Mehl", "evtl. Rahm".
_HOW_MUCH_RE = re.compile(
    r"\s*(?:(?:ca|evtl|max|min|mind)\b\.?|(?:circa|etwa|ungefähr|eventuell|optional|mindestens"
    r"|maximal|höchstens|ein\s+(?:wenig|bisschen)|nach\s+(?:belieben|bedarf|wunsch))\b|(?:nur|je)(?=\s+(?:\d|wenig|etwas)))\s*",
    re.IGNORECASE,
)
# "Butter, oder Margarine": another food for the one in front.
_OTHERWISE_RE = re.compile(r"\s*(?:oder|bzw\.?|alternativ|ersatzweise)\s+", re.IGNORECASE)
# A word that alone names a part, a cut or a kind of the food in front of it, not a second food:
# "Limetten, Saft", "Lachs, Filet", "Hackfleisch, Rind", "Schokolade, Zartbitter".
_PART_WORDS = """
    abrieb bio blatt blätter blättchen brust brüste dip filet filets
    fleisch flocken form fruchtfleisch grün hals haut huft hüfte julienne kalb keule keulen kern
    kerne knolle knollen körner lamm mark mühle nadeln natur nuggets pulver püree rind rinde
    röschen rücken saft samen schale schalen schenkel schnitzel schote schoten schulter schwein
    stange stangen steak steaks stiel stiele streifen stück stücke tranche tranchen vollkorn
    weisse weiße würfel würfeli würfelchen zartbitter zehe zehen zeste zesten zweig
    zweige cm minute minuten std stunde stunden flüssig
"""
# What the food in front of it is packed in: "Thunfisch, Dose, Saft abgegossen".
_PACK_WORDS = "beutel dose dosen flasche glas karton packung päckchen tetrapak tube"
_PARTS_OF_A_FOOD = frozenset(f"{_PART_WORDS} {_PACK_WORDS}".split())
# Words that are a part or kind only behind some foods, and a food of their own behind any other:
# "Kalbsschnitzel, Nuss" is the cut, "Schokolade, Nuss" is not.
_PARTS_BEHIND: tuple[tuple[re.Pattern[str], frozenset[str]], ...] = (
    (
        re.compile(r"kalb|rind|schwein|lamm|hirsch|reh|fleisch|schnitzel|braten"),
        frozenset({"nuss"}),
    ),
    (
        re.compile(r"\b(?:freiland|bio|hühner|land|wachtel)?-?ei(?:er|ern)?\b"),
        frozenset({"eigelb", "eiweiss", "eiweiß"}),
    ),
    (re.compile(r"schoko|kuvertüre|couverture"), frozenset({"vollmilch"})),
)
# "Schokolade, 70 % Kakao" says what the food in front holds; "35% Rahm" and "3,5%ige Milch" are
# foods that say their fat.
_SHARE = r"(?:\d+(?:[.,]\d+)?\s*)?%(?:ige[mnrs]?)?"
_HELD = (
    r"(?:\w*(?:anteil|gehalt)|[kc]a[kc]ao(?:masse|bestandteile)?|(?:milch)?fett|f\.?\s*i\.?\s*tr"
    r"|trockenmasse|säure|frucht|alkohol|vol)\b"
)
_SHARE_OF_FRONT_RE = re.compile(rf"\s*{_SHARE}\s*{_HELD}", re.IGNORECASE)
_SHARE_RE = re.compile(rf"\s*{_SHARE}(?:$|\s+(?!{_HELD}))", re.IGNORECASE)
# These take the lactose out of the one food they are said of (qualifiers in traits.json), and
# the joined name is rated food by food, so they must stand in the name of that food.
_LACTOSE_FREE = r"(?P<free>la[kc]tosefrei|vegan|pflanzlich)(?:e[mnrs]?)?"
_LACTOSE_FREE_BRACKET_RE = re.compile(rf"\s*\(\s*{_LACTOSE_FREE}\s*\)", re.IGNORECASE)
# The same said between commas, also in front of a choice ("Milch, laktosefrei oder Haferdrink").
_LACTOSE_FREE_PART_RE = re.compile(
    rf"\s*[,;]\s*{_LACTOSE_FREE}(?=\s*(?:[,;]|$)|\s+(?:oder|bzw\.?)\s)", re.IGNORECASE
)
# In front of "und" the comma stays, a second food follows: "Milch, laktosefrei und Parmesan".
_LACTOSE_FREE_RE = re.compile(_LACTOSE_FREE, re.IGNORECASE)
# How such a note is carried behind its food until the foods are told apart: no comma, which would
# make a list of a line that has none, and no round bracket, which the parser drops.
_MARK = r" [\g<free>]"
_MARK_RE = re.compile(r"\s*\[(la[kc]tosefrei|vegan|pflanzlich)\]", re.IGNORECASE)
_LACTOSE_FREE_FOOD_RE = re.compile(rf"{_LACTOSE_FREE}\s+(?P<food>.+)")
# A bracketed alternative, carried the same way: "Zucchini (oder Tomaten), Zwiebeln".
_OR_MARK_RE = re.compile(r"\s*\[oder ([^\]]+)\]")


def alternative_mark(text: str, name_of: Callable[[str], str]) -> str:
    """The foods of a bracket "(oder …)" as a mark behind the food they can stand for.

    A list rates them all, so "(oder Aubergine oder Tomaten)" counts too. Empty for no food.
    """
    names = [alternative_name(part, name_of) for part in re.split(r"\s+oder\s+", text)]
    foods = [food for name in names if name for food in named_foods(name)]
    return f" [oder {'|'.join(foods)}]" if foods else ""


def mark_lactose_free(text: str) -> str:
    """ "Rahm (laktosefrei), Zucker" with the note marked, before brackets are dropped."""
    return _LACTOSE_FREE_BRACKET_RE.sub(_MARK, text)


def listed_foods(text: str, name_of: Callable[[str], str]) -> str | None:
    """The joined name of the foods *text* lists with commas, or None when it names one food.

    ``name_of`` gives the canonical name of one piece. A note stays with the food in front of it
    ("Rindfleisch, gehackt, Zwiebeln"). None unless a food behind the comma is known by its
    department; then an unknown noun counts too, so the rating shows a gap instead of losing it.
    """
    if "," not in text and ";" not in text:
        return None
    has_capitals = text != text.lower()
    text = _LACTOSE_FREE_PART_RE.sub(_MARK, text)
    parts = [p for p in _COMMA_RE.split(text) if p]
    # "Zitronen-, Orangen- und Limettensaft" shares its last part.
    if len(parts) < _MIN_FOODS or any(p.endswith("-") for p in parts):
        return None

    foods: list[str] = []
    others: dict[int, list[str]] = {}  # what else a food may be, by its place in the list
    lactose_free: dict[int, str] = {}
    parts_with_food = 0
    has_choice = False
    for marked_part in parts:
        before = len(foods)
        other = [n for names in _OR_MARK_RE.findall(marked_part) for n in names.split("|")]
        part = _HOW_MUCH_RE.sub("", _OR_MARK_RE.sub("", marked_part), count=1)
        if foods and (otherwise := _OTHERWISE_RE.match(part)):
            if name := alternative_name(part[otherwise.end() :], name_of):
                other += named_foods(name)
                has_choice = True
            part = ""
        # "mit Butter oder Margarine" is one note, not a note and a food.
        pieces = [part] if _opens_a_note(part) else filter(None, _LAST_JOINER_RE.split(part))
        for marked in pieces:
            said = _LACTOSE_FREE_RE.fullmatch(marked.strip())
            marks = [said["free"]] if said else _MARK_RE.findall(marked)
            unmarked = "" if said else _MARK_RE.sub("", marked)
            piece = _SHARE_RE.sub(" ", unmarked).strip()
            if foods and _is_lactose_free_kind(name_of(piece), name_of(foods[-1]), name_of):
                foods[-1] = piece
            elif not _SHARE_OF_FRONT_RE.match(unmarked) and _names_a_food(
                piece,
                name_of(piece),
                name_of(foods[-1]) if foods else "",
                has_capitals=has_capitals,
            ):
                foods.append(piece)
            elif foods:  # else only adjectives so far: "sehr reife, entsteinte Zwetschgen"
                foods[-1] += f", {piece}"
            if foods and marks:
                _note_lactose_free(lactose_free, len(foods) - 1, marks)
        others.setdefault(max(len(foods) - 1, 0), []).extend(other)
        parts_with_food += len(foods) > before
    if has_choice and len(foods) == 1:
        return " oder ".join(dict.fromkeys([name_of(foods[0]), *others[0]]))
    if parts_with_food < _MIN_FOODS:
        return None  # "Butter oder Margarine, weich" keeps its choice
    # A choice inside the list ("Öl/Butter, Mehl") is joined with "und" for the same reason.
    names = list(
        dict.fromkeys(
            name
            for i, food in enumerate(foods)
            for name in (
                *_with_note(alternatives(name_of(food)), lactose_free.get(i)),
                *others.get(i, []),
            )
        )
    )
    second_is_known = any(
        department_of(_without(STATE_WORDS, name)) != OTHER
        for food in foods[1:]
        for name in named_foods(name_of(food))
    )
    return _AND.join(names) if second_is_known else None


def _without(words: frozenset[str], name: str) -> str:
    return " ".join(w for w in name.split() if w not in words)


def alternative_name(text: str, name_of: Callable[[str], str]) -> str | None:
    """The canonical name of the food behind "oder", or None when *text* names no food.

    None for "mehr", "1 Prise mehr", "nach Belieben", for the same food in another state
    ("getrocknet", "TK") and for a choice of its own or a sentence.
    """
    words = text.lower().split()
    if not words or words[0] in NOT_A_FOOD:
        return None
    name = name_of(text)
    # "Gemüse-/Hühnerbrühe" and "Gemüse- und Hühnerbrühe" are one alternative of two foods: each
    # must be a food.
    names = [name] if " oder " in text else named_foods(name)
    return name if all(names_one_food(n) for n in names) else None


def _note_lactose_free(notes: dict[int, str], food: int, said: list[str]) -> None:
    """Keep what is said of *food*: "vegan" and "pflanzlich" name another food, so they win."""
    words = [w.lower() for w in ([notes[food]] if food in notes else []) + said]
    notes[food] = next((w for w in words if not w.endswith("tosefrei")), words[0])


def _with_note(names: list[str], lactose_free: str | None) -> list[str]:
    """The names with what the line says of their food; for a choice it is open which is meant."""
    if lactose_free is None or len(names) != 1:
        return names
    return [f"{lactose_free} {names[0]}"]


def _is_lactose_free_kind(name: str, front: str, name_of: Callable[[str], str]) -> bool:
    """ "Milch, laktosefreie Milch": the second piece only says which milk it is."""
    kind = _LACTOSE_FREE_FOOD_RE.fullmatch(name)
    return kind is not None and name_of(kind["food"]) == front


def _opens_a_note(piece: str) -> bool:
    first = piece.lower().split(maxsplit=1)[:1]
    return any(w in _NOTE_STARTS or w.rstrip(".:") in _NOTE_STARTS for w in first)


def _names_a_food(piece: str, name: str, front: str, *, has_capitals: bool) -> bool:
    """Whether *piece*, with the canonical *name*, is a food of its own next to *front*."""
    # The name too: "Dose im eigenen Saft" opens with its unit.
    if not name or any(_opens_a_note(text) for text in (piece, name)):
        return False
    words = name.split()
    if all(w in STATE_WORDS for w in words):
        return False
    parts = _PARTS_OF_A_FOOD.union(*(kinds for food, kinds in _PARTS_BEHIND if food.search(front)))
    if has_capitals:
        nouns = [noun.lower() for noun in _NOUN_RE.findall(piece)]
        if not nouns or not all(noun in parts for noun in nouns):
            return bool(nouns)
    # Without a noun to go by, a food must be left when the parts and packs are taken away:
    # "1 zehe knoblauch" and "tomaten geschält" are foods, "saft" and "filet tk" are not.
    said = {w for w in words if _PARTICIPLE_RE.fullmatch(w)}
    rest = _without(parts | STATE_WORDS | said, name)
    return department_of(rest) != OTHER and not _opens_a_note(rest)
