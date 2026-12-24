"""What stands behind "oder" without being a food: "weglassen", "in Bio-Qualität", "im Winter".

Only listed words make a note. Any other noun may be a food, also one the app does not know
("Kimchi"): it is named and then leaves a gap, while a food taken for a note is lost unseen.
"""

from __future__ import annotations

import re

from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.describing_words import BEFORE_A_NOUN, only_describes

_ARTICLES = frozenset(
    {"der", "die", "das", "den", "dem", "des", "ein", "eine", "einer", "einem", "einen"}
)
# When, why or for whom: "im Winter Sauerkraut", "als Ersatz Miso", "für Mutige Kimchi".
# Small adjectives belong to the noun behind ("bei starker Hitze"), "Mutige" is one itself.
_WHO_OR_WHAT = (
    r"(?:(?:die|den|das|eine[nmr]?|alle)\s+)?"
    rf"(?-i:(?:{BEFORE_A_NOUN}|starke[mnr]?)\s+)*+[^\W\d]\S*"
)
_OPENING_RE = re.compile(
    r"(?:"
    r"im\s+(?:winter|sommer|herbst|frühling|frühjahr|notfall|idealfall|zweifel(?:sfall)?)"
    r"|am\s+(?:besten|liebsten|ehesten)"
    r"|als\s+(?:\S*(?:vegan|vegetarisch|frei|mild|leicht|gut|einfach|günstig)\w*\s+)?"
    r"\S*(?:ersatz|alternative|variante|option|version|notlösung)"
    rf"|(?:für|bei)\s+{_WHO_OR_WHAT}"
    r"|auf\s+(?:wunsch|verlangen)"
    r"|(?:je\s+)?nach\s+(?:saison|jahreszeit|belieben|geschmack|wunsch|bedarf)"
    r"|zur\s+(?:not|abwechslung)"
    r"|(?:wenn|falls)\s+(?:vorhanden|verfügbar|möglich|erhältlich|nötig)"
    r")\s*[:,]?\s+(?=\S)",
    re.IGNORECASE,
)
# What to do, how much of it and which kind: "Weglassen", "Rezept siehe unten", "Doppelte Menge".
_NOTE_WORD_RE = re.compile(
    r"[\W\d]+|(?:weg|aus)lassen|weggelassen|einfach|siehe|oben|unten|rezepte?|tipps?|verdünnen"
    r"|ersetzen|ersetzt|verwenden|nehmen|servieren|verdoppeln|halbieren|erhöhen|reduzieren|anpassen"
    r"|kann|können|geht|gehen|werden|wird|ist|sein|auch|ohne|mehr|weniger|optional\w{0,2}|nichts"
    r"|keine?[nrs]?|light|selbe[rn]|selbst|gemacht\w*|doppelte?|mengen?|geschmack|belieben|bedarf"
    r"|gestern|aufgewärmt|kontrolliert\w{0,2}|eigene[mnrs]?|fettgehalt|type?|vollkorn|halbfett"
    r"|starke[mnr]?|hitze|personen|portionen|(?:gluten|laktose|lactose|zucker|alkohol)-"
    r"|\S*temperatur|\S*qualität|\S*(?:lich|haltig)(?:e[mnrs]?)?"
)
# The word behind such a preposition belongs to it: "vom Vortag", "für Kinder".
_PREPOSITIONS = frozenset({"ab", "am", "auf", "bei", "für", "von", "vom"})
# Behind these a food may stand that nobody lists ("in Ghee gebraten", "aus Kamut", "als Kimchi").
_MADE_OF = frozenset({"als", "aus", "in", "im"})
# Only plain words: "in Sesamöl", "in Essig" and "als Milchpulver" bring a load of their own.
_PLACE_OR_FORM_RE = re.compile(
    r"dosen?|glas|gläsern?|packung|beutel|tube|öl|olivenöl|rapsöl|sonnenblumenöl|wasser|lake|salz"
    r"|saft|scheiben|stücken?|stückchen|würfeln?|streifen|ringen?|spalten|hälften|\w*form|schale"
    r"|hülsen?|ganzen|voraus|(?:back)?ofen|mixer|kühlschrank|tiefkühler|anbau|region|garten|handel"
    r"|haltung|vorrat|umgebung|\w*land|winter|sommer|herbst|frühling|ersatz|alternative|variante"
    r"|option|pulver|granulat|beilage|garnitur|dekoration|topping"
)
PACK_OR_MEDIUM_RE = re.compile(
    r"(?:dose|glas|packung|beutel|tube|\w*öl|essig|wasser|lake|salz|saft)", re.IGNORECASE
)


def without_opening(text: str) -> str:
    """ "im Winter Kimchi" and "bei Bedarf Ghee" as the food behind; "im Winter" stays."""
    while opening := _OPENING_RE.match(text):
        text = text[opening.end() :]
    return text


def says_no_food(name: str) -> bool:
    """Whether *name* is a share, an instruction or a state: "% fett", "von gestern"."""
    if name.startswith("%"):
        return True
    preposition: str | None = None
    for word in name.split():
        if word in _PREPOSITIONS or word in _MADE_OF:
            preposition = word
        elif preposition and _belongs_to(preposition, word):
            preposition = None
        elif not (_NOTE_WORD_RE.fullmatch(word) or word in _ARTICLES or only_describes(word)):
            return False
    return True


def _belongs_to(preposition: str, word: str) -> bool:
    if only_describes(word) or word in _ARTICLES:
        return False
    if _PLACE_OR_FORM_RE.fullmatch(word):
        return True
    return preposition in _PREPOSITIONS and department_of(word) == OTHER
