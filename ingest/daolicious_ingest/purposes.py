"""What a food is for, when more foods follow: "Pouletbrust zum Anbraten mit Speck".

The parser cuts a purpose off with all that stands behind it, so the bacon got lost without a
sign. Here only the purpose goes, and the rest is read like any other line: "Pouletbrust mit
Speck". ``TraitMatcher.Purposes.cs`` does the same for the traits; keep the two word lists alike.
"""

from __future__ import annotations

import re

# What a purpose goes on with: "zum Braten und Frittieren". A verb missing here is taken for a food
# nobody knows and leaves a gap; a food in here would get lost, so nothing is told by its ending.
_VERBS = (
    r"(?:an|auf|aus|ab|be|ein|unter|(?:ü|ue)ber|ver|vor|mit|nach|zer|durch|darüber|fertig|heraus)?"
    r"(?:braten|br(?:ä|ae)teln|backen|kochen|grillen|grillieren|garen|d(?:ü|ue)nsten|d(?:ä|ae)mpfen|r(?:ö|oe)sten"
    r"|schmoren|frittieren|flambieren|gratinieren|(?:ü|ue)berbacken|w(?:ä|ae)rmen|erhitzen|k(?:ü|ue)hlen"
    r"|kneten|rollen|formen|fetten|(?:ö|oe)len|pinseln|streichen|st(?:ä|ae)uben|streuen|tr(?:ä|ae)ufeln"
    r"|l(?:ö|oe)schen|gie(?:ß|ss)en|f(?:ü|ue)llen|d(?:ü|ue)nnen|runden|feinern|binden|r(?:ü|ue)hren|mischen"
    r"|schlagen|mixen|p(?:ü|ue)rieren|glasieren|legen|weichen|reiben|w(?:ä|ae)lzen|ziehen|heben"
    r"|servieren|reichen|essen|genie(?:ß|ss)en|dippen|tunken|naschen|knabbern|trinken|garnieren|verzieren"
    r"|dekorieren|marinieren|beizen|panieren|w(?:ü|ue)rzen|schmecken|s(?:ü|ue)(?:ß|ss)en|salzen|einmachen"
    r"|waschen|sp(?:ü|ue)len|wenden|mitnehmen)"
)
# "zum Braten und mehr", "zum Einfetten und für die Form"
_MORE = (
    r"(?:(?:etwas|noch|evtl\.?|eventuell|ggf\.?|ein\s+wenig|ein\s+bisschen)\s+)*mehr"
    r"|f(?:ü|ue)rs?|zum|zur|nach|(?:die|das|den|dem)\s+(?:blech|form|arbeitsfl(?:ä|ae)che|pfanne)"
    r"|(?:back)?(?:blech|form|f(?:ö|oe)rmchen)|arbeitsfl(?:ä|ae)che|(?:brat)?pfanne"
    r"|garnitur|garnierung|deko|dekoration|verzierung"
)
# "zum Bestreichen mit dem Pinsel"
_TOOLS = (
    r"(?:(?:de[mnr]|eine[mnr]|etwas|wenig|viel|hoher|mittlerer|starker|schwacher|kleiner)\s+)*"
    r"(?:(?:back)?pinsel|l(?:ö|oe)ffel|gabel|messer|schneebesen|mixer|p(?:ü|ue)rierstab|sieb|spritzbeutel"
    r"|h(?:ä|ae)nden|hand|zange|spie(?:ß|ss)(?:en)?|zahnstochern?|stäbchen|deckel|backpapier|k(?:ü|ue)chenpapier"
    r"|frischhaltefolie|alufolie|folie|hitze|temperatur|mikrowelle|grill|strohhalm)"
)
_END = r"(?![\w-])"
# "zum Beispiel" and "zum Teil" say nothing of what the food is for.
_PURPOSE = (
    r"zu[mr]\s+(?!(?:beispiel|teil)\b)\w[^,;()]*?"
    r"|f(?:ü|ue)r\s+(?:die|das|den)\s+(?:\w*form|\w*f(?:ö|oe)rmchen|\w*blech|arbeitsfl(?:ä|ae)che|(?:brat)?pfanne)"
    r"(?:\s+(?:und|oder)\s+(?:(?:die|das|den)\s+)?(?:\w*form|\w*blech|arbeitsfl(?:ä|ae)che|(?:brat)?pfanne))*"
    r"|nach\s+(?:belieben|geschmack|bedarf|wunsch|gusto)"
)
_PURPOSE_THEN_FOOD_RE = re.compile(
    rf"(?<=\S)\s+(?:{_PURPOSE})"
    r"(?=(?:\s*\([^()]*\))*\s+"
    rf"(?:mit\s+(?!(?:{_TOOLS}){_END})"
    rf"|(?:und|oder|sowie|plus|u\.|bzw\.?|&|\+)\s+(?!(?:{_VERBS}|{_MORE}){_END}))\S)"
    r"(?![^()]*\))",
    re.IGNORECASE,
)


# "Sojasauce ohne Weizen zum Würzen und Butter": behind an "ohne" the knowledge base takes "und"
# for more that is left out, "mit" for a food that is in it.
_LEFT_OUT_IN_FRONT_RE = re.compile(r"\bohne\s[^,;()]*$", re.IGNORECASE)
_BRACKETS = r"\A((?:\s*\([^()]*\))*)"
_AMOUNT = r"\s+(?:ca\.?\s*)?[\d½¼¾⅓⅔⅛]"
_AND_RE = re.compile(
    rf"{_BRACKETS}\s+(?:und|sowie|plus|u\.|&|\+)(?=\s)(?!{_AMOUNT})", re.IGNORECASE
)
_WITH_AMOUNT_RE = re.compile(rf"{_BRACKETS}\s+mit(?={_AMOUNT})", re.IGNORECASE)


def without_purpose_in_front_of_food(text: str) -> str:
    """*text* without each purpose that another food follows.

    Only behind "und" does a food lose its own amount: "zum Braten mit 100 g Speck".
    """
    while purpose := _PURPOSE_THEN_FOOD_RE.search(text):
        in_front = text[: purpose.start()]
        behind = _WITH_AMOUNT_RE.sub(r"\1 und", text[purpose.end() :])
        if _LEFT_OUT_IN_FRONT_RE.search(in_front):
            behind = _AND_RE.sub(r"\1 mit", behind)
        text = in_front + behind
    return text
