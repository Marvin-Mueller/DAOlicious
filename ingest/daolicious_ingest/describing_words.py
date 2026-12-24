"""Small words that say how a food is, and never name one: "kleine", "reife", "gefärbte".

They are listed. The word ending does not tell them apart: "tomaten", "sauerkraut", "champagner",
"vermut" and "zervelat" look like adjectives or participles too, and a line typed small has no
capitals to go by. A describing word missing here stays in the name and leaves a gap; a food
taken for one would be lost without a trace.
"""

from __future__ import annotations

import re
from itertools import dropwhile, pairwise

_ADJECTIVES = """
    klein gross groß mittler mittelgross mittelgroß winzig dick dünn fein grob lang kurz schmal
    breit flach rund ganz halb voll gestrichen gehäuft knapp gut schön übrig restlich weiter
    ander zusätzlich einzeln frisch reif unreif überreif vollreif jung neu alt roh zart knackig
    saftig fleischig weich hart fest cremig flüssig trocken feucht warm kalt lauwarm zimmerwarm
    heiss heiß mild scharf rosenscharf edelsüss edelsüß süss süß bitter salzig würzig neutral
    hell dunkl dunkel rot rötlich gelb grün weiss weiß schwarz braun violett lila rosa bunt
    glatt kraus mehlig mehligkochend festkochend vorwiegend nativ kräftig aromatisch stückig
    griffig doppelgriffig vegan vegetarisch laktosefrei lactosefrei glutenfrei alkoholfrei
    zuckerfrei biologisch bio regional handelsüblich beliebig fettarm mager küchenfertig
    kochend siedend geeignet säuerlich süsslich süßlich altbacken ofenfrisch erntefrisch tagesfrisch
    knusprig bissfest schnittfest halbfest streichfähig dickflüssig dünnflüssig durchwachsen
    kernlos grobkörnig feinkörnig handwarm eiskalt
"""
_PARTICIPLES = """
    gekühlt tiefgekühlt tiefgefroren gefroren aufgetaut gemischt getrocknet gedörrt
    gehackt feingehackt grobgehackt gemahlen gerieben feingerieben abgerieben geraspelt gerebelt
    geschält ungeschält geschnitten feingeschnitten kleingeschnitten aufgeschnitten gewürfelt
    halbiert geviertelt gehobelt gestiftelt gescheibelt gezupft abgezupft zerzupft gewaschen
    geputzt gerüstet gehäutet enthäutet entkernt entsteint entgrätet entstielt entrindet
    zerkleinert zerdrückt zerstossen zerstoßen zerbröckelt zerbröselt zerpflückt gequetscht
    gepresst kaltgepresst ausgepresst püriert passiert gemixt
    geröstet ungeröstet gebraten angebraten gebacken vorgebacken gekocht vorgekocht hartgekocht
    weichgekocht gegart vorgegart gedämpft gedünstet blanchiert gegrillt geschmolzen zerlassen
    erhitzt abgekühlt ausgekühlt geschlagen aufgeschlagen verquirlt verrührt geschwungen angerührt
    aufgelöst eingeweicht abgetropft abgegossen abgespült gespült aufgefangen
    gesalzen ungesalzen gesüsst gesüßt ungesüsst ungesüßt gezuckert ungezuckert gewürzt gefärbt
    geschwefelt ungeschwefelt behandelt unbehandelt entrahmt teilentrahmt pasteurisiert
    gebräunt gesiebt gestossen gestoßen geknackt gehäckselt gemörsert gereift eingelegt
    geräuchert mariniert gefüllt gebrochen gerollt ausgerollt ausgewallt geformt gedreht
    entfernt getrennt gereinigt ausgekratzt herausgekratzt zerteilt aufbewahrt bestäubt
    durchgepresst frischgepresst geachtelt gedrittelt feingewürfelt grobgewürfelt
    feingemahlen grobgemahlen frischgemahlen dünngeschnitten eingeschnitten ausgehöhlt abgeschält
    abgeschreckt angedrückt ausgedrückt ausgespült gewässert gebürstet geschrotet pariert angetaut
    temperiert vorgewärmt aufgekocht aufgeschäumt überbrüht abgebrüht
"""
# With "-es" these describe only in front of a food ("entrindetes, gewürfeltes Toastbrot"). Alone
# they are a noun of their own: "Gewürfeltes" can be meat or cheese and keeps its gap.
_BEFORE_A_FOOD = """
    entrindet gewürfelt feingewürfelt grobgewürfelt halbiert geviertelt geachtelt gedrittelt
    geschält ungeschält geschnitten feingeschnitten kleingeschnitten dünngeschnitten
    gewaschen geputzt gerüstet entkernt entsteint entstielt zerkleinert zerdrückt
    zerbröckelt zerbröselt zerpflückt gemahlen feingemahlen grobgemahlen frischgemahlen gerieben
    geröstet ungeröstet aufgetaut ungesalzen ungesüsst ungesüßt
"""
_ENDING = r"(?:e[nrsm]?|ste[nrsm]?)?"
_ADJECTIVE_RE = re.compile(rf"(?:{'|'.join(_ADJECTIVES.split())}){_ENDING}")
# For patterns that go on with a noun, so "gemahlenes" is safe here.
BEFORE_A_NOUN = (
    rf"(?:(?:{'|'.join(_ADJECTIVES.split())}){_ENDING}"
    rf"|(?:{'|'.join(_PARTICIPLES.split())})(?:e[nrsm]?)?)"
)
# In front of such a word: "sehr fein gemahlenes".
DEGREE = r"(?:sehr|extra|leicht|besonders)"
# Not "-es": "gehacktes" and "geräuchertes" alone are meat.
_PARTICIPLE_RE = re.compile(rf"(?:{'|'.join(_PARTICIPLES.split())})(?:e[nrm]?)?")
_BEFORE_A_FOOD_RE = re.compile(rf"(?:{'|'.join(_BEFORE_A_FOOD.split())})es")
_DESCRIBES_NEUTER_RE = re.compile(rf"{BEFORE_A_NOUN}(?<=es)")
# Words for a way of keeping food. Kept fish or meat is another food than the fresh one, so a word
# like "kaltgeräuchert" is never just dropped.
PRESERVED_RE = re.compile(
    r"räucher|raeucher|trockne|dörr|doerr|schwefel|gereift|ferment|gegoren|vergoren|salz|sauer|säuer(?!lich)|marinier|beizt|pökel"
    r"|eingelegt|eingemacht|konserv",
    re.IGNORECASE,
)
# Words that say more is in it than the name: "gefüllte, frische Nudeln", "gesalzene, feine Fische".
HOLDS_MORE_RE = re.compile(
    r"gefüllt|gemischt|gemixt|gewürzt|bestäubt|(?<!un)gesalzen", re.IGNORECASE
)
_FREE_FROM_RE = re.compile(
    r"vegan|vegetarisch|(?:la[kc]tose|gluten|alkohol|zucker)frei", re.IGNORECASE
)
_ADVERBS = """
    sehr extra leicht etwas eher nicht zu davon dazu evtl eventuell ca und oder längs quer
"""
ADVERBS = frozenset(_ADVERBS.split())
_DEGREES = frozenset(["sehr", "extra", "leicht", "besonders", "eher", "nicht", "zu"])


def only_describes(text: str) -> bool:
    """Whether every word of *text* is listed: "sehr reife", "rot gefärbte", "gehackt"."""
    words = [word.strip("-.") for word in text.lower().split()]
    return bool(words) and all(
        word in ADVERBS
        or _ADJECTIVE_RE.fullmatch(word) is not None
        or _PARTICIPLE_RE.fullmatch(word) is not None
        for word in words
    )


def describes_what_follows(parts: list[str]) -> bool:
    """Whether the first comma part only describes the food of a later one.

    "entrindetes, gewürfeltes Toastbrot" does; "Gewürfeltes, Spinat und Butter" names three foods.
    """
    first, *rest = ([w.strip("-.") for w in part.split()] for part in parts)
    states = [w.lower() for w in first]
    if not states or not all(only_describes(w) or _BEFORE_A_FOOD_RE.fullmatch(w) for w in states):
        return False
    for words in rest:
        # An amount, a joiner or a capital starts a food of its own: "Gewürfeltes, etwas Rahm".
        phrase = list(dropwhile(_says_how, words))
        if not phrase or not _DESCRIBES_NEUTER_RE.fullmatch(phrase[0]):
            return False
        for before, word in pairwise(map(str.lower, phrase)):
            if word not in ADVERBS and not _DESCRIBES_NEUTER_RE.fullmatch(word):
                return bool(_DESCRIBES_NEUTER_RE.fullmatch(before)) and not only_describes(word)
    return False


def _says_how(word: str) -> bool:
    """ "sehr" and "fein" of "sehr fein gewürfeltes Brot"."""
    return word in _DEGREES or (
        word not in ADVERBS and not word.endswith("es") and only_describes(word)
    )


def names_another_food(state: str) -> bool:
    """Whether the food without this word is another one: "geräucherte", "alkoholfreies".

    Never "gesalzene": salted nuts or butter are no other food.
    """
    return _FREE_FROM_RE.search(state) is not None or (
        PRESERVED_RE.search(state) is not None and "salz" not in state.lower()
    )
