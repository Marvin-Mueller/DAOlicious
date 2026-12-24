"""What a food is for, when more foods follow: "Pouletbrust zum Anbraten mit Speck".

The parser cuts a purpose off with all that stands behind it, so the bacon got lost without a
sign. Here only the purpose goes, and the rest is read like any other line: "Pouletbrust mit
Speck". ``TraitMatcher.Purposes.cs`` does the same for the traits; keep the two word lists alike.
"""

from __future__ import annotations

import re

# What a purpose goes on with: "zum Braten und kurz Frittieren". A verb missing here is taken for a
# food nobody knows and leaves a gap; a food in here would get lost, so nothing is told by its
# ending.
# "Voressen" is a stew.
_VERBS = (
    r"(?!voressen)"
    r"(?:(?:kurz|leicht|dann|danach|anschlie(?:ß|ss)end|sp(?:ä|ae)ter|nochmals?|auch|gut|scharf|langsam|sanft"
    r"|vorsichtig|kr(?:ä|ae)ftig|d(?:ü|ue)nn|fein|goldbraun|knusprig|direkt|sofort|hei(?:ß|ss)|warm|kalt)\s+)*"
    r"(?:an|auf|aus|ab|be|ein|unter|(?:ü|ue)ber|ver|vor|mit|nach|zer|zu|um|durch|darüber|fertig|heraus)?"
    r"(?:braten|br(?:ä|ae)teln|br(?:ä|ae)unen|backen|kochen|k(?:ö|oe)cheln|grillen|grillieren|garen|toasten"
    r"|d(?:ü|ue)nsten|d(?:ä|ae)mpfen|r(?:ö|oe)sten|schmoren|schwitzen|sautieren|frittieren|flambieren"
    r"|gratinieren|(?:ü|ue)berbacken|w(?:ä|ae)rmen|erhitzen|k(?:ü|ue)hlen|schmelzen|r(?:ä|ae)uchern|trocknen"
    r"|blanchieren|pochieren|karamell?isieren|tauen|frieren|lagern|bewahren"
    r"|kneten|rollen|wallen|formen|falten|stechen|schneiden|sch(?:ä|ae)len|fetten|buttern|(?:ö|oe)len"
    r"|pinseln|streichen|spr(?:ü|ue)hen|st(?:ä|ae)uben|mehlen|streuen|tr(?:ä|ae)ufeln|kleiden|decken"
    r"|l(?:ö|oe)schen|gie(?:ß|ss)en|f(?:ü|ue)llen|d(?:ü|ue)nnen|runden|feinern|binden|dicken|r(?:ü|ue)hren"
    r"|mischen|mengen|teilen|l(?:ö|oe)sen|sch(?:ä|ae)umen|tr(?:ä|ae)nken|wickeln|spicken|kleben"
    r"|schlagen|mixen|p(?:ü|ue)rieren|glasieren|legen|weichen|reiben|w(?:ä|ae)lzen|ziehen|heben"
    r"|servieren|richten|reichen|essen|genie(?:ß|ss)en|dippen|tunken|naschen|knabbern|trinken|garnieren"
    r"|verzieren|dekorieren|marinieren|beizen|panieren|w(?:ü|ue)rzen|schmecken|aromatisieren"
    r"|s(?:ü|ue)(?:ß|ss)en|salzen|f(?:ä|ae)rben|einmachen|waschen|sp(?:ü|ue)len|wenden|mitnehmen)"
)
_PLACE = (
    r"(?:\w*form|\w*f(?:ö|oe)rmchen|\w*blech|arbeitsfl(?:ä|ae)che|arbeitsplatte|(?:brat)?pfanne|topf"
    r"|(?:teig|kuchen|rand|boden|tisch|grill|h(?:ä|ae)nde))"
)
# "zum Braten und mehr", "zum Einfetten und für die Form", "nach Geschmack und Bedarf". A bare
# "Teig" is a food, only "den Teig" is a place.
_MORE = (
    r"(?:(?:etwas|noch|evtl\.?|eventuell|ggf\.?|ein\s+wenig|ein\s+bisschen)\s+)*mehr"
    rf"|f(?:ü|ue)rs?|zum|zur|nach|(?:die|das|den|dem)\s+{_PLACE}"
    r"|(?:back)?(?:blech|form|f(?:ö|oe)rmchen)|arbeitsfl(?:ä|ae)che|(?:brat)?pfanne"
    r"|garnitur|garnierung|deko|dekoration|verzierung"
    r"|belieben|geschmack|bedarf|wunsch|gusto|lust|laune"
)
# "zum Bestreichen mit dem Pinsel", "zum Braten mit hohem Rauchpunkt"
_TOOLS = (
    r"(?:(?:de[mnr]|eine[mnr]|etwas|wenig|viel|hohe[mnr]|mittlere[mnr]|starke[mnr]|schwache[mnr]"
    r"|kleine[mnr]|neutrale[mnr]|milde[mnr])\s+)*"
    r"(?:(?:back)?pinsel|l(?:ö|oe)ffel|gabel|messer|schneebesen|mixer|p(?:ü|ue)rierstab|sieb|spritzbeutel"
    r"|h(?:ä|ae)nden|hand|zange|spie(?:ß|ss)(?:en)?|zahnstochern?|stäbchen|deckel|backpapier|k(?:ü|ue)chenpapier"
    r"|frischhaltefolie|alufolie|folie|hitze|temperatur|mikrowelle|grill|strohhalm"
    r"|rauchpunkt|geschmack|eigengeschmack|aroma|fettgehalt|fettanteil|kakaoanteil|kakaogehalt)"
)
# "zum Schlagen mit 35 % Fett", "zum Braten mit 2 cm Höhe": how the food or the pan is. Never by the
# unit alone, "mit 5 cm Ingwer" and "mit 40 % Rum" are foods.
_MEASURES = (
    r"(?:(?:ca|mind|min|max)\.?\s*|mindestens\s+|h(?:ö|oe)chstens\s+|etwa\s+|rund\s+)?\d[\d.,/-]*\s*"
    r"(?:(?:%|prozent)\s*(?:(?:milch)?fett|kakao)(?:anteil|gehalt)?"
    r"|(?:cm|mm)\s+(?:\w+em\s+)?(?:h(?:ö|oe)he|rand|durchmesser|dicke|l(?:ä|ae)nge|breite|abstand|boden)"
    r"|°\s*c?|grad|watt)"
)
# "Sauce zum Fleisch oder Fisch": the second dish is what the sauce is for, too.
_DISH = r"(?:fleisch|fisch|gefl(?:ü|ue)gel|wild|steaks?|gem(?:ü|ue)se|salat|raclette|fondue)"
# Behind these a bare "und" may go on with them: "zum Beträufeln von Avocado und Lachs", "zum
# Servieren ohne Nüsse und Soja", "zum Grillen z.B. Zucchini und Sellerie".
_LISTING = (
    r"(?<!\w)(?:vo[nm]|ohne|statt|anstatt|anstelle|zum\s+beispiel|z\.?\s?b|bspw|beispielsweise"
    r"|wie(?!\s+(?:gewohnt|(?:ü|ue)blich|immer))|etwa(?!\s*\d))(?!\w)"
)
_END = r"(?![\w-])"
_AMOUNT = r"\s+(?:ca\.?\s*)?[\d½¼¾⅓⅔⅛]"
_WITH_FOOD = rf"mit\s+(?!{_MEASURES}|{_TOOLS}{_END})"
_AND_FOOD = (
    r"(?:und|oder|sowie|plus|u\.|bzw\.?|&|\+"
    r"|ersatzweise|alternativ|wahlweise|inkl\.?|inklusive|samt)"
)
_BRACKETS = r"(?:\s*\([^()]*\))*"
_NEXT_FOOD = rf"(?={_BRACKETS}\s+(?:{_WITH_FOOD}|{_AND_FOOD}\s+(?!(?:{_VERBS}|{_MORE}){_END}))\S)"
_NEXT_FOOD_FOR_SURE = rf"(?={_BRACKETS}\s+(?:{_WITH_FOOD}\S|{_AND_FOOD}{_AMOUNT}))"
# "zum Beispiel" and "zum Teil" say nothing of what the food is for.
_FOR = r"zu[mr]\s+(?!(?:beispiel|teil)\b)"
_PURPOSE_THEN_FOOD_RE = re.compile(
    r"(?<=\S)\s+(?:"
    rf"{_FOR}(?!{_DISH}{_END})\w(?:(?!{_LISTING})[^,;()])*?{_NEXT_FOOD}"
    rf"|{_FOR}{_DISH}(?:\s+(?:und|oder|&)\s+{_DISH}{_END})*+{_NEXT_FOOD}"
    rf"|{_FOR}\w[^,;()]*?{_NEXT_FOOD_FOR_SURE}"
    rf"|(?:f(?:ü|ue)r\s+(?:die|das|den)\s+{_PLACE}(?:\s+(?:und|oder)\s+(?:(?:die|das|den)\s+)?{_PLACE})*"
    r"|nach\s+(?:belieben|geschmack|bedarf|wunsch|gusto)(?:\s+(?:und|oder)\s+(?:belieben|geschmack|bedarf))*"
    rf"){_NEXT_FOOD})"
    r"(?![^()]*\))",
    re.IGNORECASE,
)


# "Sojasauce ohne Weizen zum Würzen und Butter": behind an "ohne" the knowledge base takes "und"
# for more that is left out, "mit" for a food that is in it.
_LEFT_OUT_IN_FRONT_RE = re.compile(r"\bohne\s[^,;()]*$", re.IGNORECASE)
_AND_RE = re.compile(
    rf"\A({_BRACKETS})\s+(?:und|sowie|plus|u\.|&|\+)(?=\s)(?!{_AMOUNT})", re.IGNORECASE
)
_WITH_AMOUNT_RE = re.compile(
    rf"\A({_BRACKETS})\s+mit(?={_AMOUNT})(?!\s+[\d.,]+\s*(?:%|prozent))", re.IGNORECASE
)
# Written the way the rating splits a line into its foods.
_OR_RE = re.compile(rf"\A({_BRACKETS})\s+(?:ersatzweise|alternativ|wahlweise)(?=\s)", re.IGNORECASE)
_INCLUDING_RE = re.compile(rf"\A({_BRACKETS})\s+(?:inkl\.?|inklusive|samt)(?=\s)", re.IGNORECASE)


def without_purpose_in_front_of_food(text: str) -> str:
    """*text* without each purpose that another food follows.

    Only behind "und" does a food lose its own amount: "zum Braten mit 100 g Speck".
    """
    while purpose := _PURPOSE_THEN_FOOD_RE.search(text):
        in_front = text[: purpose.start()]
        behind = _OR_RE.sub(r"\1 oder", text[purpose.end() :])
        behind = _WITH_AMOUNT_RE.sub(r"\1 und", _INCLUDING_RE.sub(r"\1 mit", behind))
        if _LEFT_OUT_IN_FRONT_RE.search(in_front):
            behind = _AND_RE.sub(r"\1 mit", behind)
        text = in_front + behind
    return text
