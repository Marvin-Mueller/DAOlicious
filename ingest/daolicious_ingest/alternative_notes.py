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
# Whom and when a choice is for. None of these is a food, so they may leave the name.
_PEOPLE = (
    r"(?:klein)?kindern?|babys?|erwachsenen?|jugendlichen?|schwangeren?|gästen?|besuch|familie"
    r"|person|personen|alle|mutigen?|eiligen?|anfänger|geniesser|genießer|feinschmecker"
    r"|vegan(?:er|ern|erinnen)|vegetari(?:er|ern|erinnen)|diabetikern?|sportlern?"
    r"|[\w-]*allergikern?"
)
_OCCASIONS = (
    r"bedarf|eile|zeitmangel|zeitnot|lust|hunger|fälle|alltag|feste|feiertage|partys?|weihnachten"
    r"|ostern|winter|sommer|herbst|frühling|abend|wochenende|hitze|kälte"
    r"|[\w-]*(?:intoleranz|allergie|unverträglichkeit)(?:en)?"
)
# When, why or for whom: "im Winter Sauerkraut", "als Ersatz Miso", "für Mutige Kimchi".
# Behind "für" and "bei" only listed words: in "für Thunfisch Tatar" the tuna is the food. A dish
# needs its article ("für die Sauce Miso"), else it may be half of a name.
_WHO_OR_WHAT = (
    r"(?:"
    r"(?:(?:die|den|das|eine[nmr]?|alle)\s+)?"
    rf"(?-i:(?:{BEFORE_A_NOUN}|starke[mnr]?)\s+)*+"
    rf"(?:{_PEOPLE}|{_OCCASIONS}|\S*(?:ersatz|alternative|variante|option|version))"
    r"|[^\W\d]\S*\s+(?:intoleranz|allergie|allergikern?|unverträglichkeit)"
    r"|(?:die|den|das)\s+(?:sauce|soße|salat|suppe|füllung|garnitur|dekoration|marinade|glasur)"
    r"|(?:mehr|extra)\s+(?:geschmack|aroma|farbe|biss|süsse|süße|schärfe|würze|frische)"
    r")"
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
    r")(?:\s*[:,])?\s+(?=\S)",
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
    # "etwas länger", "etwas fettärmer", "etwas Passendes". What may stand in front is listed:
    # "Geschmacksverstärker" ends in "stärker" and is a food additive.
    r"|(?:fett|zucker|salz|säure|histamin|laktose|gluten|kalorien|eiweiss|eiweiß|protein"
    r"|ballaststoff)?(?:ärm|dick|dünn|dunkl|fein|fest|frisch|früh|gröb|gröss|größ|günstig"
    r"|heiss|heiß|hell|höh|jüng|kält|klein|knackig|kräftig|kürz|läng|leicht|mager|mild|niedrig|reich|reif|säur"
    r"|schärf|schmal|schnell|spät|stärk|süss|süß|wärm|weich|weniger|würzig)er(?:e[mnrs]?)?"
    r"|(?:ähnlich|ander|einfach|leicht|passend|vergleichbar|gleichwertig)es"
)
# The word behind one of these may belong to it ("vom Vortag") or be a food nobody lists ("vom
# Hirsch", "auf Kimchi", "in Ghee gebraten", "aus Kamut").
_PREPOSITIONS = frozenset({"ab", "als", "am", "auf", "aus", "bei", "für", "in", "im", "von", "vom"})
# Only plain words: "in Sesamöl", "in Essig" and "als Milchpulver" bring a load of their own.
_PLACE_OR_FORM_RE = re.compile(
    r"dosen?|b(?:ü|ue)chsen?|glas|gläsern?|packung|beutel|tube|öl|olivenöl|rapsöl|sonnenblumenöl"
    r"|wasser|lake|salz"
    r"|saft|scheiben|stücken?|stückchen|würfeln?|streifen|ringen?|spalten|hälften|schale"
    r"|(?:back|kasten|spring|auflauf|pulver)?form"
    r"|hülsen?|ganzen|voraus|(?:back)?ofen|mixer|kühlschrank|tiefkühler|anbau|region|garten|handel"
    r"|haltung|vorrat|umgebung|\w*land|winter|sommer|herbst|frühling|ersatz|alternative|variante"
    r"|option|pulver|granulat|beilage|garnitur|dekoration|topping|art|vortag|vorabend|abend|morgen"
    r"|wochenende|stück|\w*markt|metzger|metzgerei|bäcker|bäckerei|\w*händler|laden|hofladen|hof"
    r"|bauern?|bauernhof|\w*theke|grill|herd|blech|pfanne|feld|baum|strauch|hand|tisch|teller"
    r"|wunsch|verlangen|sorte|marke"
    rf"|{_PEOPLE}|{_OCCASIONS}"
)
# "für mehr Tiefe Parmesan": whom or what it is for is not listed, so the food may be any word.
# "für die Torte" alone holds none.
UNREAD_OPENING_RE = re.compile(
    r"(?:für|bei)(?:\s+(?:die|den|das|de[mr]|eine?[nmr]?))?+(?:\s+\S+){2,6}", re.IGNORECASE
)
PACK_OR_MEDIUM_RE = re.compile(
    r"(?:dose|b(?:ü|ue)chse|glas|packung|beutel|tube|\w*öl|essig|wasser|lake|salz|saft)",
    re.IGNORECASE,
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
