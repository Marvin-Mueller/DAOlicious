"""Patterns of joining_words.py: joiners, notes, purposes and the foods they are said of."""

from __future__ import annotations

import re

from daolicious_ingest.comma_lists import (
    SHARE_NOTE,
)
from daolicious_ingest.prepared_states import HOW

# "u. a." and "u. U." are abbreviations of their own. Without spaces only a plus between two
# words joins foods, not the one of a name like "B12+D3". A capital "Plus" is part of a product
# name ("Becel Plus Margarine").
JOINER_RE = re.compile(
    r"(?:(?<=[^\W_])|(?<=[-).%]))"
    r"(?:\s+(?:und|&)\s+"
    r"|\s+(?:\+|(?-i:plus)|sowie|u)\s+|(?<!\bu\.)\s+u\.(?!\s*[a-zäöü]\.)\s*"
    r"|(?<=[^\W\d_]{3})\+(?=[^\W\d_]{3}))",
    re.IGNORECASE,
)
# Outside brackets, and not the decimal comma of "1,5 dl".
COMMA_RE = re.compile(r"(?:(?<!\d),|,(?!\d)|;)(?![^()]*\))")
BRACKET_IN_FRONT_RE = re.compile(r"\(([^()]*)\)\s*")
# "(oder Rotwein)" names another food, wherever on the piece it stands.
_OR = r"(?:\b(?:oder|bzw\.?|beziehungsweise|alternativ|od\.?)(?:\s*:\s*|\s+)|od\.)"
OR_BRACKET_RE = re.compile(rf"\(\s*{_OR}[^()]*\)", re.IGNORECASE)
OR_IN_FRONT_RE = re.compile(rf"^{_OR}\s*", re.IGNORECASE)
# Left behind when "nach Belieben Eier" goes from "Mais oder nach Belieben Eier".
DANGLING_OR_RE = re.compile(
    r"(?:^|\s+)(?:oder|bzw\.?|beziehungsweise|alternativ|od\.?)\s*:?$", re.I
)
OR_RE = re.compile(rf"(?:^|[\s,])(?:{_OR}|z\.\s*b\.\s*:?)\s*", re.IGNORECASE)

# "Saft + Schale von 1 Zitrone": two parts of one fruit, which the last word names.
_FRUIT_PART = r"(?:Saft|Schale|Abrieb|Zesten?|Fruchtfleisch)"
ENDS_WITH_FRUIT_PART_RE = re.compile(rf"(?:^|\s){_FRUIT_PART}$", re.IGNORECASE)
FRUIT_PART_OF_RE = re.compile(
    rf"(?:\w+e\s+)?{_FRUIT_PART}\s+(?:(?:von|vom|einer|eines|der|des)\s|[\d½¼¾⅓⅔])",
    re.IGNORECASE,
)
# "1 Zitrone, abgeriebene Schale + Saft": behind the fruit its parts are no foods of their own.
# Only fruit whose juice or peel recipes ask for, so "Karotten + Saft" keeps the unknown juice.
FRUIT_RE = re.compile(
    r"(?:zitrone|limette|orange|mandarine|[ck]lementine|grapefruit|pomelo|yuzu|granatapfel"
    rf"|passionsfrucht|ananas)n?(?:\s*{_FRUIT_PART})?(?![^\W_])",
    re.IGNORECASE,
)
LONE_FRUIT_PART_RE = re.compile(
    rf"(?:(?:nur|etwas|fein|[a-zäöüß]+(?:e|er|es|en))\s+)*{_FRUIT_PART}"
    r"(?:\s+(?:davon|(?:fein\s+)?(?:ab)?gerieben|ausgepresst))?",
    re.IGNORECASE,
)

_WEIGHT = r"(?:(?:abtropf|netto|füll)?gewicht|einwaage|füllmenge)"
# What a bracket or a comma says of a pack or kind: "TK-Ware", "45 % Fett i. Tr.".
PACK_NOTE_RE = re.compile(
    rf"(?:(?:tk|tiefkühl)-?(?:ware|kost|produkte?)|vom\s+vortag|{SHARE_NOTE}|{_WEIGHT})",
    re.IGNORECASE,
)
# "(à 400 g)", "(Abtropfgewicht: 240 g)": a size only when nothing follows its amount, because
# "(je 2 Eier)" names a food.
SIZE_IN_FRONT_RE = re.compile(
    r"(?:(?:à|a|je|zu|entspricht|total|insgesamt|netto|brutto)(?![^\W\d_])"
    rf"|{_WEIGHT}\b)\s*:?\s*(?:von\s+)?",
    re.IGNORECASE,
)
MEASURE_RE = re.compile(
    r"(?:gramm|kilo(?:gramm)?|milliliter|mm|port(?:ion(?:en)?|\.)|personen)", re.I
)
# "Typ 405", "Grösse M", "Sorte Charlotte": a code or a listed potato or apple, because any other
# word may be a food ("Eis, Sorte Pistazie").
KIND_RE = re.compile(
    r"(?:gr(?:ö|oe)(?:ss|ß)e|sorte|klasse|typ)\s+"
    r"(?:[a-z]{0,2}-?\d+[a-z]{0,2}|[a-z]|[smlx]+(?:-[smlx]+)?|i{2,3}"
    r"|agria|annabelle|bintje|charlotte|laura|linda|nicola|sieglinde"
    r"|boskoop|braeburn|elstar|jonagold)",
    re.IGNORECASE,
)

# "etwas mehr", "noch etwas", "extra": an amount in words, when no food follows it.
VAGUE_RE = re.compile(
    r"^(?:(?:evtl\.?|eventuell|ggf\.?|etwas|noch|ein\s+wenig|ein\s+bisschen|mehr|extra)(?=[\s,(]|$)\s*)+",
    re.IGNORECASE,
)
# One word only ("für die Form", "zum Bestreichen der Brote"): what follows may be a food. Never
# inside a word: "dafür Sesam" is sesame.
PURPOSE_RE = re.compile(
    r"(?<![\w-])(?:(?:für|fuer)(?:\s+(?:die|das|den|dem|eine|einen|ein))?|fürs|fuers|zum|zur|(?:je\s+)?nach)"
    r"\s+\w[\w-]*(?:\s+(?:der|des)\s+\w[\w-]*)?",
    re.IGNORECASE,
)
PURPOSE_AT_END_RE = re.compile(
    r"(?![^()]*\))\s+(?:für|fuer|fürs|fuers|zum|zur|nach)\s.*$", re.IGNORECASE
)
# What a purpose goes on with: "für Form und Blech", "zum Braten und Frittieren". Only words that
# name no food: a "Nudelpfanne" or "Nieren" behind it must not get lost, so a "Braten" behind any
# other joiner than "und" is the roast.
ALSO_FOR_RE = re.compile(
    r"(?:(?:die|das|den|dem)\s+)?"
    r"(?:\w*(?:form|formen|förmchen|blech|bleche|arbeitsfläche)|(?:brat)?pfanne|bedarf|belieben)",
    re.IGNORECASE,
)
ALSO_TO_RE = re.compile(
    r"braten|backen|kochen|kneten|servieren|frittieren|garnieren|verzieren|dekorieren"
    r"|marinieren|panieren|rösten|dünsten|grillen|würzen|abschmecken"
    r"|(?:an|aus)(?:braten|backen|rösten|dünsten)"
    r"|(?:aus|ein|be)(?:fetten|pinseln|rollen|stäuben|streichen|streuen|träufeln)",
    re.IGNORECASE,
)

# States that leave every food what it is, next to those of ``drop_trailing_state``.
SAME_FOOD_RE = re.compile(
    rf"{HOW}(?:geschmolzen|zerlassen|weich|kalt|warm|lauwarm|handwarm|flüssig|(?:ab)?gekühlt"
    r"|abgegossen|aufgetaut|gesiebt|passiert|püriert|gezupft|zerkleinert|zerpflückt|verlesen"
    r"|ungesalzen|(?:ab)?gespült|selbstgemacht|braun|daumengross|daumengroß|zerbröckelt|zerkrümelt|hartgekocht|heiss|heiß|trocken|mild|scharf|reif|cremig"
    r"|(?:un)?gesüsst|(?:un)?gesüßt"
    r"|nur\s+(?:(?:die|das|der|den)\s+)?(?:blätter|blättchen|blattspitzen|stiele|nadeln|grün|weisse|weiße)"
    r"|in\s+(?:\w+\s+)?(?:flocken|scheiben|würfeln?|stücken?|streifen|ringen?|stiften?"
    r"|röllchen|rädchen|scheibchen|würfelchen|schnitzen?|spalten|julienne)"
    r"|(?:mit|ohne)\s+(?:haut|schale|kerne?)|aus\s+der\s+mühle|bei\s+(?:zimmer|raum)temperatur"
    r"|frisch|roh|tiefgekühlt|gefroren|tk|optional|laktosefrei|glutenfrei|vegan|vegetarisch|bio)",
    re.IGNORECASE,
)
# States that can make another food of it ("Lachs, geräuchert").
OTHER_FOOD_RE = re.compile(
    rf"{HOW}(?:geräuchert|getrocknet|eingelegt|mariniert|gepökelt|gesalzen|gekocht|gegart|gebraten"
    r"|geröstet|gehackt|gemahlen|gepresst)",
    re.IGNORECASE,
)
# Unlisted words of the same kind ("Lachs, kaltgeräuchert") stay in the name and leave a gap.
PRESERVED_RE = re.compile(
    r"räucher|raeucher|trockne|dörr|doerr|schwefel|gereift|ferment|gegoren|vergoren|salz|sauer|säuer|marinier|beizt|pökel"
    r"|eingelegt|eingemacht|konserv",
    re.IGNORECASE,
)
SMOKED_OR_PICKLED_RE = re.compile(r"räucher|marinier|eingelegt|gereift|gedörrt", re.IGNORECASE)
# "geräucherten" is a kind of the food next to it, "Sauerkraut" and "Salzzitronen" are foods.
PRESERVED_KIND_RE = re.compile(
    r"(?:kalt|heiss|heiß|luft|sonnen)?(?:ge(?:räucher|trockne|salze|reif|dörr|pökel|beiz)|marinier"
    r"|ferment|einge(?:leg|mach))[a-zäöüß]*e[nrsm]?"
)
EITHER_RE = re.compile(r"\s+oder\s+", re.IGNORECASE)  # "tiefgekühlt oder frisch"
LONE_ADJECTIVE_RE = re.compile(r"[a-zäöüß]+(?:e|en|er|es)")
NOUN_RE = re.compile(r"(?<!\w)[A-ZÄÖÜ]")
# Tinned fish has a histamine entry of its own, found by the word "Dose".
TIN_RE = re.compile(r"[^(]*?\bdosen?\b", re.IGNORECASE)
MEAT_AND_FISH = "meat-fish"
