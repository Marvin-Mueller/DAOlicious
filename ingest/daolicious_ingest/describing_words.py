"""Small words that say how a food is, and never name one: "kleine", "frische", "rosenscharfes".

They are listed. The word ending does not tell them apart: "tomaten", "krevetten" and "sardellen"
look like "frischen", and a line typed small has no capitals to go by. An adjective missing here
stays in the name and leaves a gap; a food taken for an adjective would be lost without one.
"""

from __future__ import annotations

import re

from daolicious_ingest.prepared_states import HOW

_ADJECTIVES = """
    klein gross groß mittler mittelgross mittelgroß winzig dick dünn fein grob lang kurz schmal
    breit flach rund ganz halb voll gestrichen gehäuft knapp gut schön übrig restlich weiter
    ander zusätzlich einzeln frisch reif unreif überreif jung neu alt roh zart knackig saftig
    fleischig weich hart fest cremig flüssig trocken feucht warm kalt lauwarm heiss heiß gekühlt
    tiefgekühlt tiefgefroren gefroren aufgetaut mild scharf rosenscharf edelsüss edelsüß süss süß
    bitter salzig würzig neutral hell dunkl dunkel rot rötlich gelb grün weiss weiß schwarz braun
    violett lila rosa bunt gemischt glatt kraus mehlig mehligkochend festkochend vorwiegend
    getrocknet gehackt gemahlen gerieben geraspelt geschält ungeschält gewaschen geputzt entkernt
    entsteint geschnitten gewürfelt halbiert geviertelt gehobelt geröstet ungeröstet gesalzen
    ungesalzen gesüsst gesüßt ungesüsst ungesüßt abgetropft passiert geschmolzen gekocht gegart
    blanchiert gepresst kaltgepresst nativ kräftig aromatisch stückig griffig doppelgriffig
    vegan vegetarisch laktosefrei glutenfrei alkoholfrei zuckerfrei entrahmt teilentrahmt
    biologisch bio regional unbehandelt handelsüblich beliebig fettarm mager
"""
# "gehacktes" alone is minced meat.
_ADJECTIVE = rf"(?!gehacktes\s*$)(?:{'|'.join(_ADJECTIVES.split())})(?:e[nrsm]?|ste[nrsm]?)?"
_ADJECTIVES_RE = re.compile(rf"(?:{_ADJECTIVE}(?:\s+(?:und|oder)\s+|[\s,]+|$))+", re.IGNORECASE)
# "leicht gebräunt": how a food is, by the form of the last word. In front of it only the listed
# adverbs: "mit miso bestrichen" names a food. Foods begin and end like one too ("gersten",
# "vermicellen", "gelbwurst"), so the strong verbs are listed and the food words excluded.
_STRONG = (
    "back|brat|schmolz|hob|schnitt|rieb|riss|goss|broch|schlag|fror|wasch|strich|wog|zog|bog"
    "|sott|lass|stoss|stoß|hang|nomm|floss|leg|dorb"
)
_PARTICIPLE_RE = re.compile(
    rf"{HOW}(?:un|ab|an|auf|aus|durch|ein|vor|hart|weich|klein)?"
    r"(?!gerste|gemüse|getreide|geflügel|gewürz[a-su-zäöüß]|gelb|beeren|bee?te|berg|bernstein)"
    r"(?:ge|be|zer|ver)"
    rf"(?:[a-zäöüß]{{0,6}}(?:{_STRONG})en"
    r"|[a-zäöüß]{2,12}(?<!wurst)(?<!brot)(?<!saft)(?<!frucht)(?<!kraut)(?<!extrakt)(?<!blatt)"
    r"(?<!kompott)(?<!salat)t)"
)


def is_adjective(text: str) -> bool:
    """Whether *text* is only listed adjectives: "frische", "kleine, reife"."""
    return bool(_ADJECTIVES_RE.fullmatch(text.strip(" -")))


def is_participle(text: str) -> bool:
    """Whether *text* is one participle typed small, with or without an adverb."""
    return bool(_PARTICIPLE_RE.fullmatch(text))
