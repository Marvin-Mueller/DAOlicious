"""mentioned_words.py -- The words and wordings ``mentioned_foods`` reads steps and titles by."""

from __future__ import annotations

import re

SENTENCE_RE = re.compile(
    r"(?<!\bca)(?<!\bMin)(?<!\bStd)(?<!\bevtl)(?<!\bggf)(?<!\d)[.!?;\n]+|[!?;\n]+"
)
WORD_RE = re.compile(r"[^\W\d_]+")
#: Behind these a line names what it does not hold: "Kekse (ohne Nüsse)".
LEFT_OUT_RE = re.compile(r"\b(?:ohne|statt|frei von)\b[^,;()]*", re.IGNORECASE)

_ARTICLE = r"(?:(?:de[rnms]|die|das|eine?[nmrs]?|etwas|wenig|zusätzliche[nrs]?|jegliche[nrs]?)\s+)?"
_ADJECTIVES = r"(?:[a-zäöüß]+(?:e[nmrs]?)\s+){0,2}"
#: "Ohne Butter", "statt der Butter". "Nicht ohne Butter" and "ohne Butter und Sahne" keep theirs.
RULED_OUT_RE = re.compile(
    rf"(?<!nicht )\b(?:ohne|keine?[nmrs]?|(?:an)?statt|anstelle(?:\s+von)?|frei\s+von)"
    rf"\s+{_ARTICLE}{_ADJECTIVES}$",
    re.IGNORECASE,
)
#: The later foods of "ohne Erdnüsse, Mandeln oder Haselnüsse".
RULED_OUT_ROW_RE = re.compile(
    r"\b(?i:ohne|keine?[nmrs]?|weder)\s+(?P<foods>[^\W\d_]+(?:,\s+[^\W\d_]+)*)"
    r"(?:,\s+|\s+(?P<last>oder|noch)\s+)$"
)
ROW_GOES_ON_RE = re.compile(r"^(?:,\s+[A-ZÄÖÜ]\w+)*\s+(?:oder|noch)\s+[A-ZÄÖÜ]")
#: "So gross wie eine Walnuss", "in Form von Spaghetti", "in der Grösse einer Haselnuss".
LIKE_RE = re.compile(
    r"\b(?:(?:gro(?:ss|ß)|dick|dünn|fein|klein)\w*\s+wie|(?:grö(?:ss|ß)e|form|dicke)\s+(?:von|eine[rs]))\s+"
    r"(?:eine?[rnms]?\s+)?$",
    re.IGNORECASE,
)
SIZED_RE = re.compile(r"-?gro(?:ss|ß)", re.IGNORECASE)
#: "Falscher Hase", "Mock Duck".
MOCK_RE = re.compile(r"\b(?:falsche[rnms]?|mock|faux)\s+$", re.IGNORECASE)
#: "Zu einem Pesto mixen", "zu Spaghetti drehen": the steps make it of what is listed.
INTO_RE = re.compile(rf"\bzu\s+(?:eine[mr]\s+)?{_ADJECTIVES}$", re.IGNORECASE)
MAKING_RE = re.compile(
    r"\s+(?:\w+\s+)?(?:(?:ver|zusammen|auf|ein|an|aus)?(?:mix|pürier|arbeit|form|rühr|schneid|schlag|knet|dreh"
    r"|hobel|mahl|koch|misch|back|roll|brat|zerstoss|zerstoß|mörser)\w*)",
    re.IGNORECASE,
)
#: What the food is served with or put on is not what the step makes.
SERVED_WITH_RE = re.compile(
    rf"\b(?:mit|zu[mr]?|dazu|auf|in|im|aus|als|von|vom|für)\s+{_ARTICLE}{_ADJECTIVES}$",
    re.IGNORECASE,
)
#: "Die Guetzli 10 Minuten im Ofen backen". "Aufbacken" is for bought ones.
BAKING_RE = re.compile(r"^(?:(?!\bund\b)[^,]){0,60}\b(?:aus|fertig)?(?:backen|stechen)\b")
FREEZING_RE = re.compile(
    r"^(?:(?!\bund\b)[^,]){0,60}(?:gefrier|einfrier|glacemaschine|eismaschine)", re.IGNORECASE
)
#: Meat or bones boiled in water leave the broth of the later steps.
BOILED_MEAT_RE = re.compile(
    r"^(?=.*(?:poulet|huhn|hühn|hähnchen|rind|kalb|lamm|schwein|fleisch|knochen|fisch|gräten|karkasse))"
    r"(?=.*wasser)(?=.*(?:koch|köchel|sied|ziehen|garen))",
    re.IGNORECASE,
)
COMPOUND_RE = re.compile(r"([^\W\d_]{3,})-([^\W\d_]{3,})")
HEADING_START_RE = re.compile(r"^(?:(?:für\s+)?(?:de[rnms]|die|das)\s+)?$", re.IGNORECASE)
#: Behind these a title names what goes with the dish.
SIDE_RE = re.compile(
    r"\s(?:mit|und|an|auf|in|im|zu[mr]?|dazu|nebst|samt|sowie|&|\+)\s|[,:|]\s*|\s[-\u2013]\s",
    re.IGNORECASE,
)
#: Pulses that only weigh a pastry case down.
BLIND_BAKING_RE = re.compile(r"beschwer|blindback|blind back|blind vorback", re.IGNORECASE)
BAKING_WEIGHT_RE = re.compile(r"huelsenfr|linse|bohne|erbse|reis$")

#: Rated like an optional line: a garnish or a tip.
ASIDE_RE = re.compile(
    r"\b(?:wer mag|nach (?:belieben|wunsch|geschmack)|optional|evtl|eventuell|gerne?|allenfalls"
    r"|passt|passen|schmeckt|schmecken|dazu|serviere?n?|garniere?n?|bestreue?n?|dekoriere?n?|tipps?|variante|kann"
    r"|können)\b",
    re.IGNORECASE,
)
#: Describing words in front of the food: "glutenfreies", "geräucherten".
PHRASE_RE = re.compile(rf"\b{_ADJECTIVES}$")
#: Ends like a describing word, says nothing about the food.
NO_ADJECTIVE_RE = re.compile(
    r"^(?:ohne|keine?[nmrs]?|statt|anstelle|de[rnms]|die|eine?[nmrs]?|unter|über|ober|oder|aber|hinter|neben|zwischen|alle[rnms]?|beide[n]?|diese[rnms]?"
    r"|restliche[rnms]?|übrige[rnms]?|\w+(?:eln|ern|ieren))$",
    re.IGNORECASE,
)
#: "Mit Erdnüssen", "zu den Eiern": a list of foods names them without the "n".
DATIVE_RE = re.compile(
    r"(?<=nüsse|kerne|pilze|ische|kekse)n$|(?<=eier)n$|(?<=würste)n$|(?<=kräuter)n$", re.IGNORECASE
)
OR_WORD_RE = re.compile(r"^\s+oder\s+(?:[a-zäöüß]+\s+)?([A-ZÄÖÜ]\w+)")
WORD_OR_RE = re.compile(r"\b([A-ZÄÖÜ]\w+)\s+oder\s+(?:[a-zäöüß]+\s+)?$")
CHOICE_RE = re.compile(
    r"^\s+(?:oder|bzw\.?|beziehungsweise)\s+(?:[a-zäöüß]+e[nmrs]?\s+)?$", re.IGNORECASE
)

#: Words for a part of the dish or for a kind of food. The list names what is in it, so any of its
#: lines together may explain one; a single food needs its own line.
_PARTS = (
    r"masse|mischung|teig|boden|boeden|fuellung|sauce|saucen|sosse|sossen|pesto|sirup|glace|glacen|eis|creme|kompott"
    r"|konfituere|marmelade|guetzli|kekse?|plaetzchen|biskuit|biskuits|meringues?|baiser|brownies?|muffins?|cookies?"
    r"|scones|tartes?|tarteletten?|kuchen|torten?|pizza|quiche|lasagne|gnocchi|spaetzle|spaetzli|knoedel"
    r"|pfannkuchen|omeletten?|crepes?|waffeln?|galettes?|rouladen?|burger|frikadellen|baellchen|saltimbocca|gulasch"
    r"|curry|suppe|eintopf|pueree|pudding|porridge|granola|muesli|tiramisu|fondue|risotto|ruehrei|spiegeleier?"
    r"|omelett|hummus|guacamole|mayonnaise|dressing|vinaigrette|marinade|chutney|salsa|aioli|smoothies?|lassi|bruehe"
    r"|bouillon|fond|eischnee|streusel|krokant|karamell|ganache|paste|dip|relish|sorbet|ravioli|empanadas|tortillas?"
    r"|burritos?|tacos?|sandwich|sandwiches|gebaeck|fladen|strudel|zopf|auflauf|gratin|pie|pastete|roesti|puffer"
    r"|brote?|broetli|broetchen|marshmallows|pralinen?|truffes?|bonbons?|taetschli|salat|spiesse?|toast|wraps?|bowl"
    r"|koeftes?|koettbullar|tonkatsu|martini|latte|ragout|topf|speise"
)
_KINDS = (
    r"fleisch|fisch|fische|pilze?|nuesse|gemuese|obst|fruechte|beeren|kraeuter|gewuerze?|nudeln|pasta"
    r"|huelsenfruechte"
)
PART_RE = re.compile(rf"(?:{_PARTS})(?:n|s)?$")
KIND_RE = re.compile(rf"^(?:{_KINDS})$")
#: Baked or shaped of flour, eggs or ground nuts: made here only when the list has some,
#: or "Gnocchi" in the title would hide that they are bought. "Löffelbiskuit" always is.
BAKED_RE = re.compile(
    r"^(?:guetzli|kekse?|plaetzchen|biskuits?|meringues?|baiser|brownies?|muffins?|cookies?|scones|tartes?|tarteletten?"
    r"|kuchen|torten?|pizza|quiche|gnocchi|spaetzle|spaetzli|knoedel|pfannkuchen|omeletten?|crepes?|waffeln?|galettes?"
    r"|gebaeck|zopf|streusel|eischnee|brote?|broetli|broetchen|tortillas?|fladen)(?:masse|teig|boeden|boden|stuecken?|rondellen)?$"
)
BAKED_OF_RE = re.compile(r"mehl|griess|staerke|flocken|teig|^gemahlene?n?$|^(?:eie?r?|eiweisse?)$")
#: Enough of it for a dough, unlike the starch of a sauce.
FLOUR_RE = re.compile(r"mehl|griess|teig")
#: "Gewürzbutter" as a heading is made of the butter in the list.
SPICED_RE = re.compile(r"^(?:gewuerz|kraeuter|knoblauch|zitronen|chili)butter$")
#: The Spanish omelette, not the flatbread.
SPANISH_OMELETTE_RE = re.compile(r"\btortilla\s+(?:de|espa)", re.IGNORECASE)
#: "Milchreis" is a kind of rice, whatever milk it is cooked in.
NOT_OF_ITS_FIRST_WORD_RE = re.compile(r"^(?:milchreis|butternut|fleischtomate|eierschwa)")

#: Shapes and cuts: "Brotscheiben" is bread, and "Chilischote" of the list a chili.
CUT_RE = re.compile(
    r"(?<=\w{3})(?:scheiben?|tranchen?|stuecke?n?|stueckchen|wuerfel[in]?|wuerfeli|wuerfelchen|streifen|ringe?n?|roeschen"
    r"|stangen?|haelften?|rondellen|raspeln?|spalten?|schnitze?n?|blaetter[n]?|kugeln?|mulden?|inneres|deckel|boeden"
    r"|boden|seiten?|schoten?|zehen?|filets?|kolben|koerner[n]?)$"
)

#: What a recipe calls by a plainer name than its list: the stand-in or the sort. Only these:
#: a word may end in another food without being one ("Muskatnuss", "Kokosmilch", "Erdnussbutter").
_PLANT = r"(?:pflanzen|hafer|soja|mandel|reis|hanf|erbsen|cashew|dinkel|lupinen)"
CALLED = [
    (re.compile(called), re.compile(listed))
    for called, listed in (
        (r"^mehl$", r"mehl(?:mischung|mix)?$"),
        (r"^griess$", r"griess$"),
        (
            r"^(?:nudeln?|pasta|spaghetti|linguine|fettuccine|lasagne\w*)$",
            r"nudeln?$|^(?:kon[jy]a[ck]|shirataki)",
        ),
        (r"^(?:milch|drink)$", rf"^{_PLANT}(?:milch|drink)$"),
        (
            r"^(?:schlag)?(?:rahm|sahne|obers)$",
            rf"^(?:{_PLANT}|\w*(?:voll|halb|schlag|doppel|schlag))?(?:rahm|sahne|obers|cuisine|creme)$",
        ),
        (r"^(?:joghurt|jogurt|quark)$", rf"^{_PLANT}(?:joghurt|jogurt|quark)$|^skyralternative$"),
        (r"^(?:butter|bratbutter)$", r"^(?:pflanzenbutter|margarine|pflanzenmargarine)$"),
        (r"^\w*kaese$", r"^pflanzen\w*kaese$"),
        (
            r"^kaeses?$",
            r"kaese$|parmesan|gouda|emmentaler|gruyere|feta|mozzarella|ricotta|cheddar|camembert"
            r"|halloumi|sbrinz|pecorino|raclette|edamer|appenzeller|manchego|burrata|mascarpone",
        ),
        (
            r"^(?:hack|hackfleisch)$",
            rf"^(?:{_PLANT}|tofu|linsen|vegan|veggie|gemuese|sonnenblumen)hack$",
        ),
        (r"^geschnetzeltes$", rf"^(?:{_PLANT}|gemuese|pilz)geschnetzeltes$"),
        (r"^kartoffeln?$", r"^suesskartoffeln?$"),
        (
            r"^(?:brote?n?|broetli|broetchen)$",
            r"^(?:\w*brote?|\w*broetli|\w*broetchen|baguettes?|ciabatta\w*|toast\w*|\w*zopf|pitas?|focaccia|bagels?|semmeln?)$",
        ),
        (
            r"^pilze?n?$",
            r"^(?:champignons?|\w*seitlinge?|steinpilze?|eierschw\w+|pfifferlinge?|morcheln?|shii?take\w*|\w+pilze?)$",
        ),
    )
]  # fmt: skip
#: With these the step takes something of its own, not the stand-in of the list: "mit etwas Mehl
#: bestäuben", "die Form mit Butter ausstreichen".
ONE_OF_ITS_OWN_RE = re.compile(
    r"bestäub|bemehl|arbeitsfläche|einfett|ausfett|fetten|ausstreich|ausreib|einreib|zusätzlich",
    re.IGNORECASE,
)
#: What the whole dish is free from counts for the foods of its title.
FREE_WORD_RE = re.compile(r"\b(?:vegan|vegetarisch|\w+frei)(?=(?:e[nmrs]?)?\b)", re.IGNORECASE)
