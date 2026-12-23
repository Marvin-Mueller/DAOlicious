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
_NOTE_STARTS = (NOT_A_FOOD - {"etwas"}) | frozenset(
    [
        "ab",
        "alternativ",
        "als",
        "am",
        "an",
        "auf",
        "aus",
        "bei",
        "bis",
        "bzw",
        "ca",
        "circa",
        "davon",
        "dazu",
        "für",
        "fuer",
        "gemischt",
        "im",
        "in",
        "inkl",
        "inklusive",
        "je",
        "marke",
        "max",
        "min",
        "mind",
        "nur",
        "oder",
        "pro",
        "sorte",
        "statt",
        "typ",
        "vom",
        "von",
        "vor",
        "wenn",
        "wie",
        "z",
        "ersatzweise",
        "evtl",
        "eventuell",
        "grösse",
        "größe",
        "klasse",
        "qualität",
    ]
)
# A word that alone names a part, a cut or a kind of the food in front of it, not a second food:
# "Limetten, Saft", "Lachs, Filet", "Hackfleisch, Rind", "Schokolade, Zartbitter".
_PARTS_OF_A_FOOD = frozenset(
    [
        "abrieb",
        "bio",
        "blatt",
        "blätter",
        "blättchen",
        "brust",
        "brüste",
        "dip",
        "eigelb",
        "eiweiss",
        "eiweiß",
        "filet",
        "filets",
        "fleisch",
        "fruchtfleisch",
        "grün",
        "hals",
        "haut",
        "huft",
        "hüfte",
        "julienne",
        "kalb",
        "keule",
        "keulen",
        "kern",
        "kerne",
        "knolle",
        "knollen",
        "körner",
        "lamm",
        "mark",
        "nadeln",
        "natur",
        "nuggets",
        "pulver",
        "püree",
        "rind",
        "röschen",
        "rücken",
        "saft",
        "samen",
        "schale",
        "schalen",
        "schenkel",
        "schnitzel",
        "schulter",
        "schwein",
        "stange",
        "stangen",
        "steak",
        "steaks",
        "stiel",
        "stiele",
        "streifen",
        "stück",
        "stücke",
        "tranche",
        "tranchen",
        "vollkorn",
        "vollmilch",
        "weisse",
        "weiße",
        "würfel",
        "würfeli",
        "würfelchen",
        "zartbitter",
        "zehe",
        "zehen",
        "zeste",
        "zesten",
        "zweig",
        "zweige",
    ]
)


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
    parts_with_food = 0
    for part in parts:
        before = len(foods)
        # "mit Butter oder Margarine" is one note, not a note and a food.
        pieces = [part] if _opens_a_note(part) else filter(None, _LAST_JOINER_RE.split(part))
        for piece in pieces:
            if _names_a_food(piece, name_of(piece), has_capitals=has_capitals):
                foods.append(piece)
            elif foods:  # else only adjectives so far: "sehr reife, entsteinte Zwetschgen"
                foods[-1] += f", {piece}"
        parts_with_food += len(foods) > before
    if parts_with_food < _MIN_FOODS:
        return None  # "Butter oder Margarine, weich" keeps its choice
    # A choice inside the list ("Öl/Butter, Mehl") is joined with "und" for the same reason.
    names = list(dict.fromkeys(n for food in foods for n in alternatives(name_of(food))))
    second_is_known = any(department_of(n) not in (OTHER, FROZEN) for n in names[1:])
    return _AND.join(names) if second_is_known else None


def _opens_a_note(piece: str) -> bool:
    first = piece.lower().split(maxsplit=1)[:1]
    return any(w in _NOTE_STARTS or w.rstrip(".:") in _NOTE_STARTS for w in first)


def _names_a_food(piece: str, name: str, *, has_capitals: bool) -> bool:
    if not name or _opens_a_note(piece) or all(w in STATE_WORDS for w in name.split()):
        return False
    if has_capitals:
        nouns = [noun.lower() for noun in _NOUN_RE.findall(piece)]
        return bool(nouns) and not (len(nouns) == 1 and nouns[0] in _PARTS_OF_A_FOOD)
    return department_of(name) != OTHER and not any(
        w in _PARTS_OF_A_FOOD or _PARTICIPLE_RE.fullmatch(w) for w in piece.split()
    )
