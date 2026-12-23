"""Vegetables a line calls pickled ("rote Zwiebeln, sauer eingelegt", "eingelegte Paprika").

The twin of PickledVegetables.cs, which rates the names: both know the same vegetables, media and
describing words.
"""

from __future__ import annotations

import re
from collections.abc import Callable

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
    r"(?:[\w-]*(?:essig|essigsud|(?:ö|oe)l|lake|salz|salzwasser)|marinade|sud)"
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
_SOAKED_RE = re.compile(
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
_PLAIN_RE = re.compile(
    rf"(?:[\s,;()]*+(?:\b(?:und|oder)\s+)?(?:ohne\s+[^\W\d_]+|{_TIME}|{_STEP}|{_PURPOSE}"
    rf"|(?:in\s+)?(?:{_AMOUNT}|{_QUALITY})*+{_MILK}|(?:kalt|warm|lauwarm)\b))*+[\s,;().]*",
    re.IGNORECASE,
)
_WITHOUT_RE = re.compile(r"\bohne\s+[^\s,;]+", re.IGNORECASE)
_PICKLING_RE = re.compile(r"essig|ferment|marinade|(?:lake|sud)\b", re.IGNORECASE)
_LAID_IN_RE = re.compile(r"eingelegt(?:e[rs]?|en)?\b", re.IGNORECASE)
_JOINED_RE = re.compile(r"\s*[,&+/]\s*|\s+(?:und|oder|sowie|mit)\s+")
# In front of "eingelegt" these settle it, whatever follows.
_SAID_PICKLED_RE = re.compile(rf"sauer|\b{_IN_MEDIUM}", re.IGNORECASE)

_BEHIND_A_COMMA_RE = re.compile(
    rf"(?P<food>(?:{_DESCRIBING})*{_VEGETABLE})\s*,\s*(?P<how>(?:{_IN_MEDIUM})?{_HOW})"
    rf"eingelegt(?:e[rs]?|en)?(?=[\s,;(]|$)",
    re.IGNORECASE,
)
_IN_A_LIST_RE = re.compile(rf"(?<![\w-]){_BEHIND_A_COMMA_RE.pattern}", re.IGNORECASE)
# What the vegetable lies in and what goes into it, none of it a food to rate next to a pickle.
_HARMLESS = (
    rf"(?:{_AMOUNT}|{_QUALITY})*(?:{_MEDIUM}|{_BESIDE}|senfk(?:ö|oe)rnern?|(?:eis|leitungs|mineral)wasser|glas"
    r"|[\w-]*wasser-essig[\w-]*)(?![\w-])"
)
_LAID_IN_HARMLESS_RE = re.compile(
    rf"\s+(?:{_TIME}\s+)?(?:(?:mit\s+{_HARMLESS}\s+)?i[nm]|mit)\s+{_HARMLESS}"
    rf"(?:\s*(?:,|\b(?:und|mit)\b)\s*{_HARMLESS})*",
    re.IGNORECASE,
)
HOW_PICKLED_RE = re.compile(
    rf"(?<![\w-])(?:{_IN_MEDIUM})?{_HOW}(?P<said>eingelegt(?:e[nmrs]?)?)(?![\w-])"
    rf"(?:{_LAID_IN_HARMLESS_RE.pattern}(?![\w-]))?",
    re.IGNORECASE,
)
_LAID_IN_A_FOOD_RE = re.compile(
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
_JOINING_RE = re.compile(
    rf"(?<= ){_JOINING}|(?<![-\s]) ?[&+] ?(?=\w)"
    r"|(?<=[^\W\d_]) ?/ ?(?=[^\W\d_])|(?<=[^\W\d_]{3}) ?/ ?(?=\d)",
    re.IGNORECASE,
)
_JOINED_BRACKET_RE = re.compile(rf"\(\s*(?:{_JOINING}|und(?=\s)|[&+/])\s*([^()]+)\)", re.IGNORECASE)
# "1 Gurke und 1 Zwiebel, eingelegt": the words behind the comma speak of both.
_JOINED_IN_FRONT_RE = re.compile(
    r"(?<!-)\s+(?:und|mit)\s+"
    r"(?P<amount>(?:(?:\d[\d.,/]*|[¼½¾])\s*(?:[^\W\d_]+\.?\s+)?)?)$",
    re.IGNORECASE,
)
_COOKED = (
    r"(?:(?:auf|ein|an)?ge(?:kocht|gart|d(?:ä|ae)mpft|d(?:ü|ue)nstet|schmort|braten|legt|wendet)"
    r"|gesotten|pochiert|mariniert|abgel(?:ö|oe)scht)"
)
# "In Joghurt oder in Sojasauce" names a second medium, "und in Ringe geschnitten" a step.
_IN_ANOTHER_RE = re.compile(
    rf"(?<=\bund )(?!{_CUT_INTO})i[nm] (?P<another>(?:{_AMOUNT}|{_QUALITY})*[\w-]+)"
    rf"(?:\s+{_COOKED})?"
    r"(?=\s*(?:[,;]|$)|\s+(?:und|mit|ohne|zu[mr]|nach|f(?:ü|ue)r)\s)",
    re.IGNORECASE,
)
# The brackets of "in Essig (oder Buttermilch) eingelegt" offer another medium, no other food.
_MEDIUM_IN_FRONT_RE = re.compile(r",[^,()]*\bi[nm] [^,()]*\([^()]*\) *eingelegt", re.IGNORECASE)
_SECOND_PICKLE_RE = re.compile(
    rf"(?:(?:und|sowie|plus)\s|[&+])\s*{_BEHIND_A_COMMA_RE.pattern}", re.IGNORECASE
)
# The form in "(alternativ Sellerie, eingelegt)" is said of the other food only.
_OTHER_FOOD_PICKLED_RE = re.compile(
    rf"\(\s*(?:oder|bzw\.?|alternativ)\s[^()]*,\s*(?:{_IN_MEDIUM})?{_HOW}eingelegt\s*\)",
    re.IGNORECASE,
)
_LAST_FOOD_RE = re.compile(rf"(?<![\w-])(?P<food>(?:{_DESCRIBING})*{_VEGETABLE})$", re.IGNORECASE)
# "Kleine und grosse Zwiebeln" are one food.
_ONLY_DESCRIBING_RE = re.compile(rf"(?:^|(?<=[\s,]))(?:{_DESCRIBING})+$", re.IGNORECASE)
_DESCRIBING_RE = re.compile(_DESCRIBING, re.IGNORECASE)
_FIRST_DESCRIBING_RE = re.compile(
    rf"^(?:{_DESCRIBING})*(?:und|oder|bis)\s+(?={_DESCRIBING})", re.IGNORECASE
)
_AND_MORE_RE = re.compile(r"^\s*(?:und|mit)\s+", re.IGNORECASE)
# Each part behind the medium is read on its own, so the note of "aus dem Glas und Oliven" hides
# no food.
_NEXT_PART_RE = re.compile(r"(?:\s+[-\u2013\u2014])?\s+und\s+|\s+[-\u2013\u2014]\s+", re.IGNORECASE)
# What a line may say around a soaked vegetable without naming a food.
_NO_FOOD_RE = re.compile(
    rf"\bohne\s+[^\W\d_]+|\b{_TIME}|\b{_STEP}|\b{_CUT_INTO}|\b{_PURPOSE}|\b{_COOKED}\b|{_AMOUNT}"
    r"|\b(?:ca\.\s*)?\d[\d.,/]*\s*(?:%\s*fett\b|(?:ml|cl|dl|l|g|kg)\b)?"
    r"|\b(?:und|mit|in|im|kalt|warm|lauwarm|salz|zucker|wasser|gew(?:ü|ue)rzt)\b",
    re.IGNORECASE,
)
# FoodInMedium.cs takes these off the name before it is rated.
_PACK_RE = re.compile(
    r"\s+(?:im|(?:aus|von|in)\s+(?:de[mrn]|einer|einem)|vom)\s+\S*"
    r"(?:glas|gl(?:ä|ae)sern|dosen?|b(?:ü|ue)chsen?|k(?:ü|ue)hlregal)$",
    re.IGNORECASE,
)
_HOW_LONG_RE = re.compile(rf"^\s+{_TIME}(?=\s|[,;]|$)", re.IGNORECASE)
# "(rot)" or ", mit Sojasauce" in front of "eingelegt": the name leaves both out.
_NOTE_IN_FRONT_RE = re.compile(r"\([^()]*\)|(?<=,)\s*mit\s[^,;()]*", re.IGNORECASE)
_WORD_RE = re.compile(r"[^\W\d_]+")
_IN_FRONT_RE = re.compile(
    rf"(?:{_DESCRIBING})*(?:{_IN_MEDIUM})?{_HOW}eingelegte[nmrs]?\s+(?:{_DESCRIBING})*"
    rf"(?P<food>{_VEGETABLE})",
    re.IGNORECASE,
)
_BEHIND_RE = re.compile(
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
_KIND_RES = tuple(re.compile(kind) for kind in _KINDS)
_PIECES = (
    r"(?:schoten?|ringe?n?|w(?:ü|ue)rfel(?:chen|n)?|streifen|scheiben?|st(?:ü|ue)cke?n?|stifte?n?"
    r"|spalten?|schnitze?n?|raspeln?|r(?:ö|oe)schen|knollen?|stangen?|k(?:ö|oe)pfe?|herz(?:en)?"
    r"|b(?:ö|oe)den|fleisch|filets?|p(?:ü|ue)ree|mus|nudeln|spaghetti)"
)
_FRESH_RES = tuple(
    re.compile(rf"[\w-]*(?:{kind})(?:[nse]|en|chen|se)?-?{_PIECES}?") for kind in _KINDS
)
# Pickles and spices by their own names.
_NOT_FRESH_RE = re.compile(
    r"\b(?:essig|gew(?:ü|ue)rz|salz|senf|sauer|silber)-?[gz]"
    r"|\b(?:dill|delikate(?:ss|ß)|honig|knoblauch|fass|spreewald)-?gurke|spreew(?:ä|ae)lder"
    r"|(?:rosen|r(?:ä|ae)ucher|gew(?:ü|ue)rz)-?paprika|edels(?:ü|ue)(?:ss|ß)|rosenscharf"
    r"|ger(?:ä|ae)uchert|gemahlen|getrocknet|eingelegt|pulver|granulat|gew(?:ü|ue)rz|flocken"
    r"|kern(?:e|en|öl)?\b|samen|\bin\s.*(?:essig|lake|marinade|sud|öl)\b|\b(?:im|aus dem) glas\b"
)
# Austrian for beetroot; other "Rüben" are other vegetables.
_RED_BEET_RE = re.compile(r"\brote[nr]?[\s-]+r(?:ü|ue)be")


def only_soaked(line: str) -> bool:
    """Is the food only soaked, by the words around "eingelegt" ("in Buttermilch")?"""
    said = _LAID_IN_RE.search(line)
    if said is None or _SAID_PICKLED_RE.search(line[: said.start()] + " "):
        return False
    behind = line[said.end() :]
    match = _SOAKED_RE.match(behind)
    if match is None or _PICKLING_RE.search(_WITHOUT_RE.sub("", behind)):
        return False
    return not match["water"] or _PLAIN_RE.fullmatch(behind, match.end()) is not None


def pickled_in_front(text: str, written: str) -> str | None:
    """ "Rote Zwiebeln, sauer eingelegt" as "eingelegte rote zwiebeln", else None.

    ``written`` is the text with its brackets ("eingelegt in Wasser (mit Essig)").
    """
    match = _BEHIND_A_COMMA_RE.match(_FIRST_DESCRIBING_RE.sub("", text))
    if match is None or only_soaked(written):
        return None
    return _pickled(match).lower()


def joined_with_and(line: str) -> str:
    """The line with every joining word, "/" and "(oder …)" written as "und"."""
    line = _JOINED_BRACKET_RE.sub(r" und \1 ", " ".join(line.split()))
    line = " ".join(_JOINING_RE.sub(" und ", " ".join(line.split())).split())
    # What is left of "2 kleine + 1 grosse Zwiebel" once the parser took the size word in front.
    return re.sub(r"^(?:und|\+) (?:\d+ )?", "", line, flags=re.IGNORECASE)


def offers_another_medium(line: str, name: str) -> bool:
    """Is what a pickled vegetable's line offers in brackets only what it lies in?"""
    return pickled_vegetable(name) is not None and _MEDIUM_IN_FRONT_RE.search(line) is not None


def names_a_second_pickle(note: str) -> bool:
    """Does the bracket of "Gurken (und Sellerie, eingelegt)" name another food?"""
    return _SECOND_PICKLE_RE.match(note) is not None


def pickles_only_the_choice(line: str) -> bool:
    """Is the vegetable a line offers in brackets the pickled one, not the food in front?"""
    return _OTHER_FOOD_PICKLED_RE.search(line) is not None


def pickle_in_a_list(text: str, written: str, name_of: Callable[[str], str]) -> str | None:
    """The line with how its vegetable was pickled or soaked written in front, for reading a list.

    None for a line without such a vegetable, and for one where the medium would go without being
    read: with an unknown word in front ("spitze Paprika") the name does not rate as pickled.
    Both texts come from ``joined_with_and``; ``name_of`` gives the name of one piece.

    "Zwiebeln, eingelegt in Essig, Zucker und Salz, Tomaten" lists onions and tomatoes, so what
    pickles goes with the onions. Milk or wine is a food of its own and stays in the list.
    """
    match = _IN_A_LIST_RE.search(text)
    if match is None:
        return None
    front = text[: match.start()]
    pickled = f"{_pickled_with(front)}{_pickled(match)}"
    if not _reads_as_pickled(re.split(r"[,;]\s", pickled)[-1], name_of):
        return None
    behind = _IN_ANOTHER_RE.sub(r"\g<another>", text[match.end() :])
    laid = _LAID_IN_HARMLESS_RE.match(behind)
    if laid:
        behind = behind[laid.end() :]
    elif laid := _LAID_IN_A_FOOD_RE.match(behind):
        behind = f", {laid['medium']}{behind[laid.end() :]}"
    behind = _HOW_LONG_RE.sub("", behind)
    # "In Reisessig und Sojasauce": what is left there is no part of the vinegar.
    behind = _NEXT_PART_RE.sub(", ", _AND_MORE_RE.sub(", ", behind))
    if not only_soaked(written):
        return f"{pickled}{behind}"
    # As a list, because "gurke und 1 zwiebel" would keep the amount in its name.
    front = _JOINED_IN_FRONT_RE.sub(lambda m: f", {m['amount']}" if m["amount"] else m[0], front)
    # "In Milch aus dem Glas": the milk is not read here, and nothing else would tell of it.
    return f"{front}{match['food']}{behind}" if laid or not behind.strip() else None


def is_understood(written: str, name: str, name_of: Callable[[str], str]) -> bool:
    """Does the name keep a line strict that ``pickle_in_a_list`` took the medium from?

    A pickled vegetable has to be read as one, whatever stands behind it by now ("eingelegte Gurken
    aus dem Keller" is not). A soaked one has nothing left that says so, and "in Milch und mit
    Rotwein abgelöscht" is only read when the wine is named. ``written`` has its brackets.
    """
    said = _LAID_IN_RE.search(written)
    if said is None or not only_soaked(written):
        foods = _JOINED_RE.split(name)
        named_pickled = [_PACK_RE.sub("", food) for food in foods if _LAID_IN_RE.search(food)]
        is_named = named_pickled or any("essiggurke" in food for food in foods)
        return bool(is_named) and all(pickled_vegetable(food) for food in named_pickled)
    notes = " ".join(_NOTE_IN_FRONT_RE.findall(written[: said.start()]))
    named = set(_WORD_RE.findall(name.lower()))
    words = _unread_words(notes, written[said.end() :])
    return all(
        word.lower() in named or named.issuperset(_WORD_RE.findall(name_of(word)) or [word])
        for word in words
    )


def says_only_soaked(note: str, behind: str) -> bool:
    """Does a bracket only say that the food in front was soaked ("klein, eingelegt in Milch"), with
    nothing in it or ``behind`` it that could be another food?

    "Eingelegt in Milch und Sojasauce" and "(eingelegt in Milch), mit Sojasauce mariniert" are not.
    """
    said = _LAID_IN_RE.search(note)
    if said is None or not only_soaked(note):
        return False
    # A bracket also describes without an ending: "klein", "rot".
    return all(
        _DESCRIBING_RE.fullmatch(f"{word} ") or _DESCRIBING_RE.fullmatch(f"{word}e ")
        for word in _unread_words(f"{note[: said.start()]} {behind}", note[said.end() :])
    )


def _unread_words(front: str, behind: str) -> list[str]:
    """The words around "eingelegt" and its medium that may name a food."""
    medium = _SOAKED_RE.match(behind)
    rest = behind[medium.end() :] if medium else behind
    return _WORD_RE.findall(_NO_FOOD_RE.sub(" ", f"{front} {rest}"))


def _reads_as_pickled(piece: str, name_of: Callable[[str], str]) -> bool:
    name = name_of(piece)
    return pickled_vegetable((foods_of_pickled_line(name) or [name])[-1]) is not None


def _pickled(match: re.Match[str]) -> str:
    ending = "r" if match["er"] else "s" if match["es"] else ""
    return f"eingelegte{ending} {match['food']}"


def _tail(text: str) -> int:
    """Where to look for the last food: searching a long list from its start takes seconds."""
    return max(0, len(text) - 100)


def _pickled_with(front: str) -> str:
    """The foods joined to the pickled vegetable in front, as a list and the vegetables pickled."""
    behind = ""
    while joined := _JOINED_IN_FRONT_RE.search(front, _tail(front)):
        front = front[: joined.start()]
        if _ONLY_DESCRIBING_RE.search(f"{front} "):
            front = _ONLY_DESCRIBING_RE.sub("", f"{front} ")
            break
        behind = f", {joined['amount']}{behind}"
        food = _LAST_FOOD_RE.search(front, _tail(front))
        if food is None:
            break
        front, behind = front[: food.start()], f"{_pickled(food)}{behind}"
    return f"{front}{behind}"


def foods_of_pickled_line(name: str) -> list[str]:
    """The foods of a joined line with a pickled vegetable in it, each by its own name, else none.

    The word in front says it of every vegetable behind it: "eingelegte gurken und zwiebeln" are
    pickled gherkins and pickled onions.
    """
    foods = [f.strip() for f in _JOINED_RE.split(name) if f.strip()]
    if len(foods) == 1 or not any(pickled_vegetable(f) for f in foods):
        return []
    named: list[str] = []
    in_front = False
    for food in foods:
        in_front = in_front or _IN_FRONT_RE.fullmatch(food) is not None
        spread = f"eingelegte {food}"
        named.append(spread if in_front and _IN_FRONT_RE.fullmatch(spread) else food)
    return named


def pickled_vegetable(name: str) -> tuple[str, str] | None:
    """The vegetable of a pickled one, as named and bare, or None: "eingelegte rote perlzwiebeln"
    is ("perlzwiebel", "zwiebel").

    Neither the pickling nor a colour may match a title: "Burger mit eingelegtem Rettich" is not
    about the onions on it, and "Rotes Curry" is not about red ones.
    """
    match = _IN_FRONT_RE.fullmatch(name) or _BEHIND_RE.fullmatch(name)
    if match is None:
        return None
    food = match["food"]
    bare = next(m for kind in _KIND_RES if (m := kind.search(food)))
    return food[: bare.end()], bare.group()


def is_fresh(name: str, vegetable: str) -> bool:
    """Is a line, or a food in it, the bare ``vegetable``, a kind or a cut of it?

    "Hokkaidokürbis", "kürbiswürfel" and "kürbis und karotten" are for "kürbis"; "paprikapulver"
    is no pepper and "essiggurke" not fresh.
    """
    kinds = [
        fresh for kind, fresh in zip(_KIND_RES, _FRESH_RES, strict=True) if kind.search(vegetable)
    ]
    return any(
        fresh.fullmatch(word)
        for food in foods_of_pickled_line(name) or _JOINED_RE.split(name)
        if not _NOT_FRESH_RE.search(food)
        for word in _RED_BEET_RE.sub("bete", food).split()
        for fresh in kinds
    )
