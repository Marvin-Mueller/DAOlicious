"""What stands behind "oder" without being a food: "weglassen", "in Bio-Qualität", "im Winter".

Only listed words make a note. Any other noun may be a food, also one the app does not know
("Kimchi"): it is named and then leaves a gap, while a food taken for a note is lost unseen.
"""

from __future__ import annotations

import re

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
    # "für Thunfisch Salat" is one dish, so the tuna must stay in the name.
    r")\s*[:,]?\s+(?=\S)(?!(?:salat|suppe|sauce|soße|eintopf|auflauf|bowl)\b)",
    re.IGNORECASE,
)
# What to do, how much of it and which kind: "Weglassen", "Rezept siehe unten", "Doppelte Menge".
_NOTE_WORD_RE = re.compile(
    r"[\W\d]+|(?:weg|aus)lassen|weggelassen|einfach|siehe|oben|unten|rezepte?|tipps?|verdünnen"
    r"|ersetzen|ersetzt|verwenden|nehmen|servieren|verdoppeln|halbieren|erhöhen|reduzieren|anpassen"
    r"|kann|können|geht|gehen|werden|wird|ist|sein|auch|ohne|mehr|weniger|optional\w{0,2}|nichts"
    r"|keine?[nrs]?|light|selbe[rn]|selbst|gemacht\w*|doppelte?|mengen?|geschmack|belieben|bedarf"
    r"|gestern|aufgewärmt|kontrolliert\w{0,2}|eigene[mnrs]?|fettgehalt|type?|vollkorn|halbfett"
    r"|besten|liebsten|ehesten|wenn|falls|vorhanden|verfügbar|möglich|erhältlich|nötig"
    r"|gar|garnieren|kochen|lassen|(?:nach)?würzen|abschmecken|variieren|verzichten|austauschen"
    r"|dazugeben|hinzufügen|mitkochen|familie|tage?|stunden?|minuten?|wochen?|unterwegs"
    r"|starke[mnr]?|hitze|personen|portionen|(?:gluten|laktose|lactose|zucker|alkohol)-"
    r"|\S*temperatur|\S*qualität|\S*lich(?:e[mnrs]?)?"
    # "etwas länger", "etwas fettärmer", "etwas Passendes".
    r"|\w*(?:ärm|dick|dünn|dunkl|fein|fest|frisch|früh|gröb|gröss|größ|günstig|heiss|heiß|hell"
    r"|höh|jüng|kält|klein|knackig|kräftig|kürz|läng|leicht|mager|mild|niedrig|reich|reif|säur"
    r"|schärf|schmal|schnell|spät|stärk|süss|süß|wärm|weich|weniger|würzig)er(?:e[mnrs]?)?"
    r"|(?:ähnlich|ander|einfach|leicht|passend|vergleichbar|gleichwertig)es"
)
# The word behind one of these may belong to it ("vom Vortag") or be a food nobody lists ("vom
# Hirsch", "auf Kimchi", "in Ghee gebraten", "aus Kamut").
_PREPOSITIONS = frozenset({"ab", "als", "am", "auf", "aus", "bei", "für", "in", "im", "von", "vom"})
# Only plain words: "in Sesamöl", "in Essig" and "als Milchpulver" bring a load of their own.
_PLACE_OR_FORM_RE = re.compile(
    r"dosen?|glas|gläsern?|packung|beutel|tube|öl|olivenöl|rapsöl|sonnenblumenöl|wasser|lake|salz"
    r"|saft|scheiben|stücken?|stückchen|würfeln?|streifen|ringen?|spalten|hälften|schale"
    r"|(?:back|kasten|spring|auflauf|pulver)?form"
    r"|hülsen?|ganzen|voraus|(?:back)?ofen|mixer|kühlschrank|tiefkühler|anbau|region|garten|handel"
    r"|haltung|vorrat|umgebung|\w*land|winter|sommer|herbst|frühling|ersatz|alternative|variante"
    r"|option|pulver|granulat|beilage|garnitur|dekoration|topping|art|vortag|vorabend|abend|morgen"
    r"|wochenende|stück|\w*markt|metzger|metzgerei|bäcker|bäckerei|\w*händler|laden|hofladen|hof"
    r"|bauern?|bauernhof|\w*theke|grill|herd|blech|pfanne|feld|baum|strauch|hand|tisch|teller"
    r"|wunsch|verlangen|sorte|marke|kindern?|erwachsenen?|gästen?|veganer|vegetarier|allergiker"
    r"|mutige"
)
PACK_OR_MEDIUM_RE = re.compile(
    r"(?:dose|glas|packung|beutel|tube|\w*öl|essig|wasser|lake|salz|saft)", re.IGNORECASE
)


def without_opening(text: str) -> str:
    """ "im Winter Kimchi" and "bei Bedarf Ghee" as the food behind; "im Winter" stays.

    So does "für Knoblauch frisch": without a food behind it, the opening may name the food.
    """
    while (opening := _OPENING_RE.match(text)) and not says_no_food(text[opening.end() :].lower()):
        text = text[opening.end() :]
    return text


def says_no_food(name: str) -> bool:
    """Whether *name* is a share, an instruction or a state: "% fett", "von gestern"."""
    if name.startswith("%"):
        return True
    after_preposition = False
    for word in name.split():
        if word in _PREPOSITIONS:
            after_preposition = True
        elif after_preposition and _PLACE_OR_FORM_RE.fullmatch(word):
            after_preposition = False
        elif not (_NOTE_WORD_RE.fullmatch(word) or word in _ARTICLES or only_describes(word)):
            return False
    return True
