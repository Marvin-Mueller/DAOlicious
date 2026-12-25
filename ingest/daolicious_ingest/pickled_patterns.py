"""Patterns of pickled_vegetables.py: vegetables, media and the words around them.

The twin of ``PickledVegetables.cs`` in DAOlicious.Knowledge: change a word list in both.
"""

from __future__ import annotations

import re

# Any other word next to the vegetable can be a second food ("eingelegte Heringe Zwiebeln").
_DESCRIBING = (
    r"(?:(?:(?:hell|dunkel)?(?:rot|gelb|gr(?:ü|ue)n|orangen?|violett|schwarz|wei(?:ss|ß)|bunt)"
    r"|gemischt|klein|gro(?:ss|ß)|jung|fein|ganz|halb|halbiert|frisch|zart|dick|d(?:ü|ue)nn|lang|rund"
    r"|knackig|w(?:ü|ue)rzig|pikant|mild|scharf|s(?:ü|ue)(?:ss|ß)|sauer|saur"
    r"|t(?:ü|ue)rkisch|griechisch|italienisch|japanisch|koreanisch|asiatisch"
    r"|gesch(?:ä|ae)lt|geschnitten|gehobelt|gew(?:ü|ue)rfelt|geviertelt|gegrillt|ger(?:ö|oe)stet|gekocht)"
    r"e[nmrs]?|mini|baby|bio|lila|rosa)\s+"
)
_VEGETABLE = (
    r"[\w-]*?(?:(?P<er>k(?:ü|ue)rbis|sellerie|rettich|daikon|blumenkohl|kohlrabi|wei(?:ss|ß)(?:kohl|kabis))"
    r"|(?P<es>wei(?:ss|ß)kraut|gem(?:ü|ue)se)"
    r"|gurken?|zwiebel(?:n|chen|ringe?)?|schalotten?|karotten?|m(?:ö|oe)hren?|r(?:ü|ue)ebli|rettiche"
    r"|artischocken?(?:herz(?:en)?|b(?:ö|oe)den)?|peperoni|peperoncini|pepperoni|pfefferoni|pfefferonen"
    r"|paprika(?:schoten?)?|jalape[nñ]os?|chilis?|chilischoten?|radieschen|bete|beete|randen?"
    r"|maisk(?:ö|oe)lbchen|maiskolben|zucchini|zucchetti)"
)
# In front of "eingelegt" only these pickle; in milk, buttermilk or water a vegetable is soaked.
_MEDIUM = (
    r"(?:(?:[^\W\d_]+e[mr]|etwas|viel|wenig)\s+)*"
    r"(?:[\w-]*(?:essig(?:essenz|sud)?|(?:ö|oe)l|lake|salz|salzwasser)|marinade|sud)"
)
_BESIDE = r"(?:zucker|wasser|dill|senf|kr(?:ä|ae)utern?|gew(?:ü|ue)rzen?)"
_IN_MEDIUM = (
    rf"i[nm]\s+(?:{_BESIDE}\s*(?:,|und|&|\+)\s*)*{_MEDIUM}"
    rf"(?:\s*(?:,|und|&|\+)\s*(?:{_MEDIUM}|{_BESIDE}))*\s+"
)
_HOW = (
    r"(?:(?:selbst|selber|hausgemacht|frisch|leicht|mild|scharf|pikant|w(?:ü|ue)rzig"
    r"|s(?:ü|ue)(?:ss|ß)|sauer|s(?:ü|ue)(?:ss|ß)sauer)(?:\s*-\s*|\s+(?:und\s+)?))*"
    r"(?:(?:s(?:ü|ue)(?:ss|ß)-?)?sauer|selbst)?"
)
# Behind "eingelegt" everything still says pickled ("in Zucker und Essig", "im Glas", "und in Stifte
# geschnitten") except a milk product or plain water right there. A comma or "und" starts another
# step or says what it is served in ("eingelegt, in Joghurt").
_AMOUNT = (
    r"(?:(?:ca\.?|etwa|rund|gut|knapp)\s+)?(?:\d[\d.,/]*|[¼½¾])\s*(?:-\s*\d+\s*)?"
    r"(?:ml|cl|dl|l|liter|g|kg|el|tl|tassen?|bechern?)\s+"
)
_QUALITY = r"(?:[^\W\d_]+e[mrs]|ein|etwas|viel|wenig|reichlich|warm|kalt|lauwarm)\s+"
_WATER_QUALITY = (
    r"(?:(?:kalt|eiskalt|lauwarm|warm|hei(?:ss|ß)|kochend|siedend|klar|frisch)(?:e[mrs])?|ein|etwas|viel|wenig"
    r"|reichlich|gen(?:ü|ue)gend)\s+"
)
_MILK = r"[\w-]*(?:milch|sahne|rahm|obers|jogh?urt|quark|kefir|skyr|schmand)\b"
_TIME = (
    r"(?:(?:f(?:ü|ue)r|(?:ü|ue)ber|w(?:ä|ae)hrend|mindestens|mind\.?|ca\.?|circa|etwa|rund|kurz)\s+)*"
    r"(?:(?:\d[\d.,/]*|[¼½¾]|(?:eine?|zwei|drei|einige)(?:\s+(?:halbe|ganze))?)"
    r"\s*(?:(?:-|bis)\s*\d+\s*)?(?:min(?:uten?)?|stunden?|std|h|tagen?|tage?|nacht)\b\.?|nacht\b|kurz\b)"
    r"(?:\s+lang\b)?"
)
_CUT_INTO = (
    r"in\s+(?:(?:fein|d(?:ü|ue)nn|dick|klein|grob|gro(?:ss|ß)|halb)e\s+)?"
    r"(?:ringe|streifen|scheiben|w(?:ü|ue)rfel|st(?:ü|ue)cke|stifte|spalten)\b"
)
_CUT = rf"{_CUT_INTO}\s+"
_STEP = (
    rf"(?:(?:dann|danach|anschlie(?:ß|ss)end|wieder|gut|leicht|kurz|fein|grob|klein|d(?:ü|ue)nn)\s+|{_CUT})*"
    r"(?:ab(?:getropft|gegossen|gesp(?:ü|ue)lt|geschreckt|gek(?:ü|ue)hlt)|ausge(?:dr(?:ü|ue)ckt|presst)"
    r"|(?:trocken\s*)?getupft|gewaschen|gesp(?:ü|ue)lt|gew(?:ä|ae)ssert|gek(?:ü|ue)hlt|geschnitten"
    r"|gehackt|gew(?:ü|ue)rfelt|halbiert|geviertelt|gesch(?:ä|ae)lt|gehobelt)\b"
)
SOAKED_RE = re.compile(
    rf"\s+(?:\(?{_TIME}\)?\s+)?\(?i[nm]\s+(?:"
    rf"(?P<water>(?:{_AMOUNT}|{_WATER_QUALITY})*(?:eis|leitungs|mineral)?wasser\b)|(?:{_AMOUNT}|{_QUALITY})*{_MILK})"
    r"(?!\s+(?:(?!und\s)[^\s,;]+\s+)?(?:ab|aus|ge|blan)[^\W\d_]*(?:t|en)\b)",
    re.IGNORECASE,
)
# What the line is for, with nothing said of the water: "zum Garnieren", but not "zum Fermentieren".
_PURPOSE = (
    r"(?:nach\s+(?:belieben|bedarf|wunsch|wahl)|zu[mr]\s+(?:garnieren|garnitur|servieren|bestreuen"
    r"|belegen|dekorieren|dekoration|deko)|f(?:ü|ue)r\s+(?:die|den|das)\s+(?:garnitur|deko|salat|suppe"
    r"|sauce|so(?:ß|ss)e|f(?:ü|ue)llung|belag))\b"
)
# Water is plain only if nothing follows it but this: anything unknown can be what pickles.
# Possessive, because "kurz" fits several of these: trying every split doubles with each word.
PLAIN_RE = re.compile(
    rf"(?:[\s,;()]*+(?:\b(?:und|oder)\s+)?(?:ohne\s+[^\W\d_]+|{_TIME}|{_STEP}|{_PURPOSE}"
    rf"|(?:in\s+)?(?:{_AMOUNT}|{_QUALITY})*+{_MILK}|(?:kalt|warm|lauwarm)\b))*+[\s,;().]*",
    re.IGNORECASE,
)
WITHOUT_RE = re.compile(r"\bohne\s+[^\s,;]+", re.IGNORECASE)
PICKLING_RE = re.compile(r"essig|ferment|marinade|(?:lake|sud)\b", re.IGNORECASE)
LAID_IN_RE = re.compile(r"eingelegt(?:e[rs]?|en)?\b", re.IGNORECASE)
JOINED_RE = re.compile(r"\s*[,&+/]\s*|\s+(?:und|oder|sowie|mit)\s+")
# In front of "eingelegt" these settle it, whatever follows.
SAID_PICKLED_RE = re.compile(rf"sauer|\b{_IN_MEDIUM}", re.IGNORECASE)

BEHIND_A_COMMA_RE = re.compile(
    rf"(?P<food>(?:{_DESCRIBING})*{_VEGETABLE})\s*,\s*(?P<how>(?:{_IN_MEDIUM})?{_HOW})"
    rf"eingelegt(?:e[rs]?|en)?(?=[\s,;(]|$)",
    re.IGNORECASE,
)
IN_A_LIST_RE = re.compile(rf"(?<![\w-]){BEHIND_A_COMMA_RE.pattern}", re.IGNORECASE)
# What the vegetable lies in and what goes into it, none of it a food to rate next to a pickle.
_HARMLESS = (
    rf"(?:{_AMOUNT}|{_QUALITY})*(?:{_MEDIUM}|{_BESIDE}|senfk(?:ö|oe)rnern?|(?:eis|leitungs|mineral)wasser|glas"
    r"|[\w-]*wasser-essig[\w-]*)(?![\w-])"
)
LAID_IN_HARMLESS_RE = re.compile(
    rf"\s+(?:{_TIME}\s+)?(?:(?:mit\s+{_HARMLESS}\s+)?i[nm]|mit)\s+{_HARMLESS}"
    rf"(?:\s*(?:,|\b(?:und|mit)\b)\s*{_HARMLESS})*",
    re.IGNORECASE,
)
HOW_PICKLED_RE = re.compile(
    rf"(?<![\w-])(?:{_IN_MEDIUM})?{_HOW}(?P<said>eingelegt(?:e[nmrs]?)?)(?![\w-])"
    rf"(?:{LAID_IN_HARMLESS_RE.pattern}(?![\w-]))?",
    re.IGNORECASE,
)
LAID_IN_A_FOOD_RE = re.compile(
    rf"\s+(?:{_TIME}\s+)?(?:in|mit)\s+(?:{_AMOUNT}|{_QUALITY})*(?P<medium>[\w-]+)"
    rf"(?:\s+{_TIME})?(?=\s*(?:[,;]|$)|\s+(?:und|mit|ohne|zu[mr]|nach|f(?:ü|ue)r)\s)",
    re.IGNORECASE,
)
# Every way to join two foods, a choice too: whichever it is, the line has to be rated for both.
# Written as "und" before anything else is read, so no pattern below misses one of them.
_JOINING = (
    r"(?:und\s*/\s*oder|oder|bzw\.?|beziehungsweise|respektive|resp\.?|alternativ|ersatzweise|wahlweise"
    r"|sowie|plus|u\.)(?=\s)(?:\s+(?:auch|alternativ|ersatzweise|wahlweise)(?=\s))?"
)
JOINING_RE = re.compile(
    rf"(?<= ){_JOINING}|(?<![-\s]) ?[&+] ?(?=\w)"
    r"|(?<=[^\W\d_]) ?/ ?(?=[^\W\d_])|(?<=[^\W\d_]{3}) ?/ ?(?=\d)",
    re.IGNORECASE,
)
JOINED_BRACKET_RE = re.compile(rf"\(\s*(?:{_JOINING}|und(?=\s)|[&+/])\s*([^()]+)\)", re.IGNORECASE)
# "1 Gurke und 1 Zwiebel, eingelegt": the words behind the comma speak of both.
JOINED_IN_FRONT_RE = re.compile(
    r"(?<!-)\s+(?:und|mit)\s+"
    r"(?P<amount>(?:(?:\d[\d.,/]*|[¼½¾])\s*(?:[^\W\d_]+\.?\s+)?)?)$",
    re.IGNORECASE,
)
_COOKED = (
    r"(?:(?:auf|ein|an)?ge(?:kocht|gart|d(?:ä|ae)mpft|d(?:ü|ue)nstet|schmort|braten|legt|wendet)"
    r"|gesotten|pochiert|mariniert|abgel(?:ö|oe)scht)"
)
# "In Joghurt oder in Sojasauce" names a second medium, "und in Ringe geschnitten" a step.
IN_ANOTHER_RE = re.compile(
    rf"(?<=\bund )(?!{_CUT_INTO})i[nm] (?P<another>(?:{_AMOUNT}|{_QUALITY})*[\w-]+)"
    rf"(?:\s+{_COOKED})?"
    r"(?=\s*(?:[,;]|$)|\s+(?:und|mit|ohne|zu[mr]|nach|f(?:ü|ue)r)\s)",
    re.IGNORECASE,
)
# The brackets of "in Essig (oder Buttermilch) eingelegt" offer another medium, no other food.
MEDIUM_IN_FRONT_RE = re.compile(r",[^,()]*\bi[nm] [^,()]*\([^()]*\) *eingelegt", re.IGNORECASE)
SECOND_PICKLE_RE = re.compile(
    rf"(?:(?:und|sowie|plus)\s|[&+])\s*{BEHIND_A_COMMA_RE.pattern}", re.IGNORECASE
)
# The form in "(alternativ Sellerie, eingelegt)" is said of the other food only.
OTHER_FOOD_PICKLED_RE = re.compile(
    rf"\(\s*(?:oder|bzw\.?|alternativ)\s[^()]*,\s*(?:{_IN_MEDIUM})?{_HOW}eingelegt\s*\)",
    re.IGNORECASE,
)
LAST_FOOD_RE = re.compile(rf"(?<![\w-])(?P<food>(?:{_DESCRIBING})*{_VEGETABLE})$", re.IGNORECASE)
# "Kleine und grosse Zwiebeln" are one food.
ONLY_DESCRIBING_RE = re.compile(rf"(?:^|(?<=[\s,]))(?:{_DESCRIBING})+$", re.IGNORECASE)
DESCRIBING_RE = re.compile(_DESCRIBING, re.IGNORECASE)
FIRST_DESCRIBING_RE = re.compile(
    rf"^(?:{_DESCRIBING})*(?:und|oder|bis)\s+(?={_DESCRIBING})", re.IGNORECASE
)
AND_MORE_RE = re.compile(r"^\s*(?:und|mit)\s+", re.IGNORECASE)
# Each part behind the medium is read on its own, so the note of "aus dem Glas und Oliven" hides
# no food.
NEXT_PART_RE = re.compile(r"(?:\s+[-\u2013\u2014])?\s+und\s+|\s+[-\u2013\u2014]\s+", re.IGNORECASE)
# What a line may say around a soaked vegetable without naming a food.
NO_FOOD_RE = re.compile(
    rf"\bohne\s+[^\W\d_]+|\b{_TIME}|\b{_STEP}|\b{_CUT_INTO}|\b{_PURPOSE}|\b{_COOKED}\b|{_AMOUNT}"
    r"|\b(?:ca\.\s*)?\d[\d.,/]*\s*(?:%\s*fett\b|(?:ml|cl|dl|l|g|kg)\b)?"
    r"|\b(?:und|mit|in|im|kalt|warm|lauwarm|salz|zucker|wasser|gew(?:ü|ue)rzt)\b",
    re.IGNORECASE,
)
# FoodInMedium.cs takes these off the name before it is rated.
PACK_RE = re.compile(
    r"\s+(?:im|(?:aus|von|in)\s+(?:de[mrn]|einer|einem)|vom)\s+\S*"
    r"(?:glas|gl(?:ä|ae)sern|dosen?|b(?:ü|ue)chsen?|k(?:ü|ue)hlregal)$",
    re.IGNORECASE,
)
HOW_LONG_RE = re.compile(rf"^\s+{_TIME}(?=\s|[,;]|$)", re.IGNORECASE)
# "(rot)" or ", mit Sojasauce" in front of "eingelegt": the name leaves both out.
NOTE_IN_FRONT_RE = re.compile(r"\([^()]*\)|(?<=,)\s*mit\s[^,;()]*", re.IGNORECASE)
WORD_RE = re.compile(r"[^\W\d_]+")
IN_FRONT_RE = re.compile(
    rf"(?:{_DESCRIBING})*(?:{_IN_MEDIUM})?{_HOW}eingelegte[nmrs]?\s+(?:{_DESCRIBING})*"
    rf"(?P<food>{_VEGETABLE})",
    re.IGNORECASE,
)
BEHIND_RE = re.compile(
    rf"(?:{_DESCRIBING})*(?P<food>{_VEGETABLE})\s+{_HOW}eingelegt", re.IGNORECASE
)

# One vegetable per entry, with the names it goes by.
_KINDS = (
    r"gurke",
    r"zwiebel",
    r"schalotte",
    r"karotte|m(?:ö|oe)hre|r(?:ü|ue)ebli",
    r"artischocke",
    r"peperoni|peperoncini|pepperoni|pfefferoni|pfefferone",
    r"paprika",
    r"jalape[nñ]o",
    r"chili",
    r"k(?:ü|ue)rbis|hokkaido|butternut",
    r"sellerie",
    r"rettich|daikon",
    r"radieschen",
    r"blumenkohl",
    r"kohlrabi",
    r"wei(?:ss|ß)(?:kohl|kabis|kraut)",
    r"bete|beete|rande",
    r"maisk(?:ö|oe)lbchen|maiskolben",
    r"zucchini|zucchetti",
    r"gem(?:ü|ue)se",
)
KIND_RES = tuple(re.compile(kind) for kind in _KINDS)
_PIECES = (
    r"(?:schoten?|ringe?n?|w(?:ü|ue)rfel(?:chen|n)?|streifen|scheiben?|st(?:ü|ue)cke?n?|stifte?n?"
    r"|spalten?|schnitze?n?|raspeln?|r(?:ö|oe)schen|knollen?|stangen?|k(?:ö|oe)pfe?|herz(?:en)?"
    r"|b(?:ö|oe)den|fleisch|filets?|p(?:ü|ue)ree|mus|nudeln|spaghetti)"
)
FRESH_RES = tuple(
    re.compile(rf"[\w-]*(?:{kind})(?:[nse]|en|chen|se)?-?{_PIECES}?") for kind in _KINDS
)
# Pickles and spices by their own names.
NOT_FRESH_RE = re.compile(
    r"\b(?:essig|gew(?:ü|ue)rz|salz|senf|sauer|silber)-?[gz]"
    r"|\b(?:dill|delikate(?:ss|ß)|honig|knoblauch|fass|spreewald)-?gurke|spreew(?:ä|ae)lder"
    r"|(?:rosen|r(?:ä|ae)ucher|gew(?:ü|ue)rz)-?paprika|edels(?:ü|ue)(?:ss|ß)|rosenscharf"
    r"|ger(?:ä|ae)uchert|gemahlen|getrocknet|eingelegt|pulver|granulat|gew(?:ü|ue)rz|flocken"
    r"|kern(?:e|en|öl)?\b|samen|\bin\s.*(?:essig|lake|marinade|sud|öl)\b|\b(?:im|aus dem) glas\b"
)
# Austrian for beetroot; other "Rüben" are other vegetables.
RED_BEET_RE = re.compile(r"\brote[nr]?[\s-]+r(?:ü|ue)be")
