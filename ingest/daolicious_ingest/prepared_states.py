"""How the cook prepares a food, written behind it without a comma: "Eglifilets entgrätet".

The comma rule drops such a state ("Zwiebeln, fein gehackt"). Without the comma it stayed in
the name, and the knowledge base no longer found the food's histamine entry ("salami am stück",
"tomaten halbiert"). Only states that leave the food what it is are listed. Not listed, because
they name another food: "getrocknet", "geräuchert", "gekocht", "eingelegt", "geröstet", "roh".
"""

from __future__ import annotations

import re

#: Adverbs in front of a state or an adjective: "fein gehackt", "frisch gemahlener".
HOW = r"(?:(?:sehr|ganz|fein|grob|klein|frisch|l(?:ä|ae)ngs|quer|gut|leicht|d(?:ü|ue)nn|dick)\s+)*"
# Harmless on some foods only: minced meat and fish have histamine entries of their own (and
# must never read as the fresh cut), and freshly pressed juice or cold-pressed oil is a product.
_MINCED = r"(?:gehackt|gemahlen)"
_PRESSED = r"gepresst"
_STATE = (
    r"(?:entgr(?:ä|ae)tet|entkernt|entsteint|ger(?:ü|ue)stet|geputzt|gewaschen|gesch(?:ä|ae)lt"
    r"|halbiert|geviertelt|gew(?:ü|ue)rfelt|aufgeschnitten|geschnitten|gehobelt|geraspelt"
    r"|gerieben|geh(?:ä|ae)utet|zerdr(?:ü|ue)ckt|abgetropft|abgezupft|verquirlt|zimmerwarm|k(?:ü|ue)chenfertig"
    r"|in\s+(?:[\w-]+\s+){1,2}geschnitten|(?:am|im|an\s+einem)\s+st(?:ü|ue)ck"
    rf"|{_MINCED}|{_PRESSED})"
)
# The food takes as little as it can, so every adverb and state behind it is in the chain.
_CHAIN_RE = re.compile(
    rf"^(?P<food>.*?\S)(?P<chain>\s+{HOW}{_STATE}(?:(?:\s+(?:und|oder|&))?\s+{HOW}{_STATE})*)$",
    re.IGNORECASE,
)
_ONLY_HOW_RE = re.compile(HOW, re.IGNORECASE)
_MINCED_RE = re.compile(rf"\b{_MINCED}\b", re.IGNORECASE)
_PRESSED_RE = re.compile(rf"\b{_PRESSED}\b", re.IGNORECASE)

# Plants (and eggs, chocolate) that stay the same food when chopped or ground, matched on the
# end of the last word. An unlisted food keeps its state: a gap is safer than fresh meat. No
# bare "nuss": "Kalbsnuss" is a cut.
_CHOPPED_WORDS = """
    zwiebel zwiebeln schalotte schalotten knoblauch knoblauchzehe knoblauchzehen lauch
    petersilie basilikum koriander dill minze pfefferminze schnittlauch rosmarin thymian salbei
    estragon majoran oregano kerbel kräuter bärlauch rucola spinat
    tomate tomaten peperoni peperoncini peperoncino paprika chili chilis chilischote chilischoten
    karotte karotten rüebli möhre möhren sellerie ingwer pilze champignons steinpilze gurke gurken
    cornichons oliven kapern kürbis kürbiskerne pinienkerne sonnenblumenkerne cashewkerne
    mandel mandeln haselnuss haselnüsse walnuss walnüsse baumnuss baumnüsse erdnüsse cashewnüsse
    pekannüsse macadamianüsse paranüsse pistazien schokolade
    pfeffer kümmel kreuzkümmel zimt nelken kardamom fenchelsamen leinsamen mohn sesam
"""
_CHOPPED = "|".join(_CHOPPED_WORDS.split())
_CHOPPED_FOOD_RE = re.compile(
    rf"(?:[\w-]+(?:e|er|es|en)\s+)*(?:[\w-]*(?:{_CHOPPED})|nüsse|eier|ei)", re.IGNORECASE
)
_GARLIC_RE = re.compile(r"(?:.*\s)?knoblauch(?:zehen?)?", re.IGNORECASE)
# An unlisted state in front of the chain ("Kartoffeln gekocht und geschält").
_CUT_IN_TWO_RE = re.compile(
    r".*(?:\s(?:und|oder|sowie|bzw\.?|beziehungsweise)|[&+/,-])", re.IGNORECASE
)
_JOINER_RE = re.compile(r"\s+(?:und|oder|&)\s+", re.IGNORECASE)
_BUTTER_RE = re.compile(r"(?<=butter)\s+(?:weich|kalt|fl(?:ü|ue)ssig)$", re.IGNORECASE)


def drop_trailing_state(text: str) -> str:
    """*text* without the preparation written behind the food.

    A bare state ("fein gehackt"), a chain with a state that may change this food ("Rindfleisch
    geputzt und gehackt") and one joined to a state that stays stay whole.
    """
    text = _BUTTER_RE.sub("", text)
    match = _CHAIN_RE.match(text)
    if match is None:
        return text
    food, chain = match["food"], match["chain"]
    foods = _JOINER_RE.split(food)
    if (
        _ONLY_HOW_RE.fullmatch(f"{food} ")
        or _CUT_IN_TWO_RE.fullmatch(food)
        or (_MINCED_RE.search(chain) and not all(map(_CHOPPED_FOOD_RE.fullmatch, foods)))
        or (_PRESSED_RE.search(chain) and not all(map(_GARLIC_RE.fullmatch, foods)))
    ):
        return text
    return food


def minced_stays_the_same(food: str) -> bool:
    """True when every one of the foods is still the same when chopped or ground, unlike meat."""
    return all(map(_CHOPPED_FOOD_RE.fullmatch, _JOINER_RE.split(food.strip())))
