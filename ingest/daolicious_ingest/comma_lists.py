"""Lines that list several foods with commas: "Zwiebeln, Tomaten und Gurken", "Salz, Pfeffer".

A comma usually starts a note on the food in front of it ("Zwiebeln, fein gehackt", "Zitrone,
Saft"), and the name drops it. When a second food follows instead, dropping it would hide that
food from the histamine and lactose rating, so such a line is joined with "und" like "Zwiebeln
und Tomaten" and the knowledge base rates every food (sources.md, "joined lines").
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.departments import FROZEN, OTHER, department_of
from daolicious_ingest.either_or import NOT_A_FOOD, STATE_WORDS, alternatives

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
_PARTICIPLE_RE = re.compile(r"(?:un)?ge\w+(?:t|en)")

# A piece that opens with one of these says something of the food in front of it:
# "Hackfleisch, vom Rind", "Joghurt, ohne Zucker", "Kartoffeln, Sorte Charlotte".
_NOTE_START_WORDS = """
    ab alternativ als am an auf aus bei bis bzw ca circa davon dazu ersatzweise eventuell evtl für
    fuer gemischt grösse größe im in inkl inklusive je klasse marke max min mind nur oder pro
    qualität sorte statt typ vom von vor wenn wie z
"""
_NOTE_STARTS = (NOT_A_FOOD - {"etwas"}) | frozenset(_NOTE_START_WORDS.split())
# A word that alone names a part, a cut or a kind of the food in front of it, not a second food:
# "Limetten, Saft", "Lachs, Filet", "Hackfleisch, Rind", "Schokolade, Zartbitter".
_PART_WORDS = """
    abrieb bio blatt blätter blättchen brust brüste dip eigelb eiweiss eiweiß filet filets
    fleisch flocken form fruchtfleisch grün hals haut huft hüfte julienne kalb keule keulen kern
    kerne knolle knollen körner lamm mark mühle nadeln natur nuggets pulver püree rind rinde
    röschen rücken saft samen schale schalen schenkel schnitzel schote schoten schulter schwein
    stange stangen steak steaks stiel stiele streifen stück stücke tranche tranchen vollkorn
    vollmilch weisse weiße würfel würfeli würfelchen zartbitter zehe zehen zeste zesten zweig
    zweige
"""
# What the food in front of it is packed in: "Thunfisch, Dose, Saft abgegossen".
_PACK_WORDS = "beutel dose dosen flasche glas karton packung päckchen tetrapak tube"
_PARTS_OF_A_FOOD = frozenset(f"{_PART_WORDS} {_PACK_WORDS}".split())
# "Kalbsschnitzel, Nuss": the cut. Behind any other food it is a nut.
_MEAT_RE = re.compile(r"kalb|rind|schwein|lamm|hirsch|reh|fleisch|schnitzel|braten")
_CUT_NUT = "nuss"
# "Schokolade, 70 % Kakao" says what the food holds.
_SHARE_RE = re.compile(r"\d+(?:[.,]\d+)?\s*%")
# These take the lactose out of the one food they are said of (qualifiers in traits.json), and
# the joined name is rated food by food, so they must stand in the name of that food.
_LACTOSE_FREE = r"(?P<free>la[kc]tosefrei|vegan|pflanzlich)(?:e[mnrs]?)?"
_LACTOSE_FREE_RE = re.compile(_LACTOSE_FREE, re.IGNORECASE)
_LACTOSE_FREE_BRACKET_RE = re.compile(rf"\s*\(\s*{_LACTOSE_FREE}\s*\)", re.IGNORECASE)
_LACTOSE_FREE_FOOD_RE = re.compile(rf"{_LACTOSE_FREE}\s+(?P<food>.+)")


def lactose_free_as_note(text: str) -> str:
    """ "Rahm (laktosefrei), Zucker" as "Rahm, laktosefrei, Zucker", before brackets are dropped."""
    return _LACTOSE_FREE_BRACKET_RE.sub(r", \g<free>", text)


def listed_foods(text: str, name_of: Callable[[str], str]) -> str | None:
    """The joined name of the foods *text* lists with commas, or None when it names one food.

    ``name_of`` gives the canonical name of one piece. A note stays with the food in front of it
    ("Rindfleisch, gehackt, Zwiebeln"). None unless a food behind the comma is known by its
    department; then an unknown noun counts too, so the rating shows a gap instead of losing it.
    """
    if "," not in text and ";" not in text:
        return None
    has_capitals = text != text.lower()
    parts = [p for p in _COMMA_RE.split(text) if p]
    # "Zitronen-, Orangen- und Limettensaft" shares its last part.
    if len(parts) < _MIN_FOODS or any(p.endswith("-") for p in parts):
        return None

    foods: list[str] = []
    lactose_free: dict[int, str] = {}
    parts_with_food = 0
    for part in parts:
        before = len(foods)
        # "mit Butter oder Margarine" is one note, not a note and a food.
        pieces = [part] if _opens_a_note(part) else filter(None, _LAST_JOINER_RE.split(part))
        for piece in pieces:
            if foods and (free := _LACTOSE_FREE_RE.fullmatch(piece.strip())):
                lactose_free[len(foods) - 1] = free["free"].lower()
            elif foods and _is_lactose_free_kind(name_of(piece), name_of(foods[-1]), name_of):
                foods[-1] = piece
            elif _names_a_food(
                piece, name_of(piece), foods[-1] if foods else "", has_capitals=has_capitals
            ):
                foods.append(piece)
            elif foods:  # else only adjectives so far: "sehr reife, entsteinte Zwetschgen"
                foods[-1] += f", {piece}"
        parts_with_food += len(foods) > before
    if parts_with_food < _MIN_FOODS:
        return None  # "Butter oder Margarine, weich" keeps its choice
    # A choice inside the list ("Öl/Butter, Mehl") is joined with "und" for the same reason.
    names = list(
        dict.fromkeys(
            name
            for i, food in enumerate(foods)
            for name in _with_note(alternatives(name_of(food)), lactose_free.get(i))
        )
    )
    second_is_known = any(department_of(n) not in (OTHER, FROZEN) for n in names[1:])
    return _AND.join(names) if second_is_known else None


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
    if not name or any(_opens_a_note(text) for text in (piece, name)) or _SHARE_RE.match(piece):
        return False
    if all(w in STATE_WORDS for w in name.split()):
        return False
    parts = _PARTS_OF_A_FOOD
    if _MEAT_RE.search(front.lower()):
        parts |= {_CUT_NUT}
    if has_capitals:
        nouns = [noun.lower() for noun in _NOUN_RE.findall(piece)]
        return not all(noun in parts for noun in nouns)
    return department_of(name) != OTHER and not any(
        w in parts or _PARTICIPLE_RE.fullmatch(w) for w in piece.split()
    )
