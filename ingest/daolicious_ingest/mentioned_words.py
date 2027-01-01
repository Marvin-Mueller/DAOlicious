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
    rf"(?<![Nn]icht )\b(?i:(?:ohne|weder|keine?[nmrs]?|(?:an)?statt|anstelle(?:\s+von)?|frei\s+von)"
    rf"\s+{_ARTICLE}){_ADJECTIVES}$"
)
#: "Butter weglassen", "auf Butter verzichten". Where somebody only can, the food is in the recipe.
GONE_RE = re.compile(
    r"^\s+(?:(?:ganz|einfach|komplett|dabei|hier)\s+)*weg(?:ge)?lassen\b", re.IGNORECASE
)
GIVEN_UP_RE = re.compile(rf"\b(?i:auf\s+{_ARTICLE}){_ADJECTIVES}$")
GIVING_UP_RE = re.compile(r"^\s+(?:\w+\s+)?verzichte[nt]?\b", re.IGNORECASE)
MAY_RE = re.compile(r"\b(?:kann|können|könnt|darf|dürfen|wer|wenn|falls|für)\b", re.IGNORECASE)
#: The later foods of "ohne Erdnüsse, Mandeln oder Haselnüsse".
RULED_OUT_ROW_RE = re.compile(
    r"\b(?i:ohne|keine?[nmrs]?|weder)\s+(?P<foods>[^\W\d_]+(?:,\s+[^\W\d_]+)*)"
    r"(?:,\s+|\s+(?P<last>oder|noch)\s+)$"
)
#: "Ohne Pilze, Butter oder Margarine zugeben" may add the butter, so it stays a food.
ADDING_RE = re.compile(
    r"\b(?:(?:hin)?zu|bei|dazu|darunter|darüber|unter)(?:geben|fügen|streuen|giessen|gießen|mischen|rühren|ziehen)\b",
    re.IGNORECASE,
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
#: "Zu einem Pesto mixen": a part of the dish that comes out of the bowl. "Rahm zu den Erdnüssen
#: mischen" and "zu gerösteten Nüssen mischen" put something to a food that is there already.
INTO_ONE_RE = re.compile(rf"\bzu\s+eine[mr]\s+{_ADJECTIVES}$", re.IGNORECASE)
MAKING_RE = re.compile(
    r"\s+(?:\w+\s+)?(?:(?:ver|zusammen|auf|ein|an|aus)?(?:mix|pürier|arbeit|form|rühr|schneid|schlag|knet|dreh"
    r"|hobel|mahl|koch|misch|back|roll|brat|zerstoss|zerstoß|mörser)\w*)",
    re.IGNORECASE,
)
#: "Zu Spaghetti drehen", "zu kleinen Brötchen formen": without "einem" only a new shape says so.
INTO_SHAPE_RE = re.compile(
    r"\bzu\s+(?!(?:de[rnm]|alle[rn]?|beiden|diese[rnm]|unsere[rnm]|ihre[rnm]|(?:rest|übr)\w+)\s)"
    rf"{_ADJECTIVES}$",
    re.IGNORECASE,
)
SHAPING_RE = re.compile(
    r"\s+(?:\w+\s+)?(?:ver|aus|auf|ein)?(?:arbeit|form|dreh|hobel|mahl|roll|schneid)\w*",
    re.IGNORECASE,
)
SHAPED_RE = re.compile(r"(?:nudeln?|spaghetti|tagliatelle|linguine|fettuccine|mehl)$")
#: What the food is served with or put on is not what the step makes.
SERVED_WITH_RE = re.compile(
    rf"\b(?:mit|zu[mr]?|dazu|auf|in|im|aus|als|von|vom|für)\s+{_ARTICLE}{_ADJECTIVES}$",
    re.IGNORECASE,
)
#: "Die Guetzli 10 Minuten im Ofen backen". "Aufbacken" is for bought ones.
BAKING_RE = re.compile(r"^(?:(?!\bund\b)[^,]){0,60}\b(?:aus|fertig)?(?:backen|stechen)\b")
#: Bread that is only warmed, or prepared as the packet says, may be bought.
WARMED_RE = re.compile(r"wärm|aufback|röst|toast|grill|auftau|aufgetaut", re.IGNORECASE)
PACKET_RE = re.compile(r"packung|päckchen|verpackung|gekauft|fertigprodukt", re.IGNORECASE)
#: Somebody works a dough: "Den Teig kneten", "zu einem Teig verrühren".
DOUGH_WORKED_RE = re.compile(
    r"teig(?:e?s)?\b.*(?:knet|rühr|misch|form|roll|ruhen|gehen|verarbeit)|(?:knet|rühr|misch)\w*.*teig\b",
    re.IGNORECASE,
)
#: Ice cream that is only frozen here. "Aus dem Gefrierfach nehmen" says it was ready, and what is
#: put into the freezer or frozen again may be bought.
FREEZING_RE = re.compile(
    r"^(?:(?!\bund\b|\b(?:wieder|erneut|nochmals?)\b)[^,]){0,60}"
    r"(?:\b(?:tief)?gefrier(?:en|t)\b|glacemaschine|eismaschine)",
    re.IGNORECASE,
)
LEFTOVER_RE = re.compile(r"\b(?:rest|übrig)\w*", re.IGNORECASE)
#: "Poulet mit Wasser und 1 TL Salz aufkochen" leaves the broth of the later steps. The meat itself
#: has to go into the water, and enough of it; rinsing it, or a "Fleischtomate", makes no broth.
MEAT_BOILED_RE = re.compile(
    r"^(?:(?:das|die|den)\s+)?"
    r"(?:(?:suppen)?(?:huhn|poulet|hähnchen|fleisch)|(?:suppen|rinds?|rinder|kalbs?|lamm|schweine?s?|hühner)?knochen"
    r"|(?:poulet|huhn|hühner|hähnchen|rinds?|rinder|kalbs?|lamm|schweine?s?|suppen)"
    r"(?:fleisch|schenkel|brust|brüste|keulen?|flügeli?|haxen?|braten|karkassen?))"
    r"(?:,|\s+(?:in|mit|und))\s+(?:(?:\d[\d.,]*\s*(?:l|liter|dl|ml)|reichlich|viel|dem|kalte[mns]|kochende[mns]|gesalzene[mn])\s+)*"
    r"wasser\b(?!.*(?:spül|wasch|wäss|träuf|pinsel|sprüh|tupf|brüh|bouillon|fond\b)).*(?:koch|köchel|sied|ziehen|garen)",
    re.IGNORECASE,
)
#: "2 TL Brühe" is powder out of a jar, whatever was boiled before.
BROTH_POWDER_RE = re.compile(r"\b(?:TL|KL|Teelöffel|Würfel)\s+$", re.IGNORECASE)
COMPOUND_RE = re.compile(r"([^\W\d_]{3,})-([^\W\d_]{3,})")
HEADING_START_RE = re.compile(r"^(?:(?:für\s+)?(?:de[rnms]|die|das)\s+)?$", re.IGNORECASE)
#: Behind these a title names what goes with the dish.
SIDE_RE = re.compile(
    r"\s(?:mit|und|an|auf|in|im|zu[mr]?|dazu|nebst|samt|sowie|&|\+)\s|[,:|]\s*|\s[-\u2013]\s",
    re.IGNORECASE,
)
#: Pulses that only weigh a pastry case down.
BLIND_BAKING_RE = re.compile(r"beschwer|blindback|blind back|blind vorback", re.IGNORECASE)
#: The sentence beside it still means them: "Hülsenfrüchte und Papier entfernen".
WEIGHTS_HANDLED_RE = re.compile(r"papier|folie|entfernen|herausnehmen|getrocknete", re.IGNORECASE)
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
    r"^(?:ohne|keine?[nmrs]?|statt|anstelle|de[rnms]|die|eine?[nmrs]?|unter|über|ober|oder|aber|hinter|neben|zwischen|passen|alle[rnms]?|beide[n]?|diese[rnms]?"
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
    r"masse|mischung|teig|boden|boeden|fuellung|sauce|saucen|sosse|sossen|pesto|sirup|glace|glacen|creme|kompott"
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
    r"|huelsenfruechte|teigwaren?"
)
#: "Butterreis" is rice, "Erdbeereis" ice cream.
PART_RE = re.compile(
    rf"(?:(?<!bee)(?<!zucke)(?<!wasse)reis|(?:(?<!r)|(?<=beer)|(?<=zucker)|(?<=wasser))eis|{_PARTS})(?:n|s)?$"
)
KIND_RE = re.compile(rf"^(?:{_KINDS})$")
#: Baked or shaped of flour, eggs or ground nuts: made here only when the list has some,
#: or "Gnocchi" in the title would hide that they are bought. "Löffelbiskuit" always is.
BAKED_RE = re.compile(
    r"^(?:guetzli|kekse?|plaetzchen|biskuits?|meringues?|baiser|brownies?|muffins?|cookies?|scones|tartes?|tarteletten?"
    r"|kuchen|torten?|pizza|quiche|gnocchi|spaetzle|spaetzli|knoedel|pfannkuchen|omeletten?|crepes?|waffeln?|galettes?"
    r"|gebaeck|zopf|streusel|eischnee|brote?|broetli|broetchen|tortillas?|fladen)(?:masse|teig|boeden|boden|stuecken?|rondellen)?$"
)
BAKED_OF_RE = re.compile(r"mehl|griess|staerke|flocken|teig|^gemahlene?n?$|^(?:eie?r?|eiweisse?)$")
#: Shaped of a dough, so somebody has to work one: in the oven bought ones only get hot.
OF_A_DOUGH_RE = re.compile(r"^(?:gnocchi|spaetzl[ei]|knoedel)$")
#: Bought ready as often as made: served with the dish, only a sentence that makes them says so.
OFTEN_BOUGHT_RE = re.compile(
    r"(?:pesto|glace|glacen|eis|sorbet|gnocchi|spaetzl[ei]|knoedel|ravioli|hummus|mayonnaise|aioli|guacamole"
    r"|kekse?|guetzli|cookies?|biskuits?|brownies?|waffeln?|pfannkuchen|crepes?|meringues?|toast|wraps?|roesti|chutney"
    r"|salsa|brote?n?s?|broetli|broetchen|tortillas?|fladen|zopf|pizza|granola|muesli|streusel|krokant|marshmallows"
    r"|pralinen?|puffer|frikadellen|(?:vanille|karamell?|schokoladen?)(?:sauce|sosse))$"
)
#: "Mit Pesto", "dazu passen Spätzli": no "the" says that it is there already.
_PORTIONS = r"(?:kugeln?|scheiben?|stück|portion|löffel|klecks|tupfer)"
_HOW_MANY = r"(?:(?:je(?:weils)?|etwas|wenig|viel|gutem|\d+(?:\s?[-\u2013/]\s?\d+)?|[½¼¾])\s+){0,3}"
SERVED_BARE_RE = re.compile(
    rf"\b(?:mit|zu|auf|als|dazu(?:\s+(?:passt|passen|gibt\s+es|schmeckt|schmecken))?)\s+{_HOW_MANY}"
    rf"(?:(?:\w+\s+)?{_PORTIONS}\s+)?"
    rf"(?!de[rnms]\s|die\s|das\s|eine)(?:{_ADJECTIVES})$",
    re.IGNORECASE,
)
#: "Glace dazu servieren", "Je 1 Kugel Glace daraufgeben".
BARE_START_RE = re.compile(
    rf"^{_HOW_MANY}(?:(?:\w+\s+)?{_PORTIONS}\s+)?(?!de[rnms]\s|die\s|das\s|eine)(?:{_ADJECTIVES})$",
    re.IGNORECASE,
)
SERVING_RE = re.compile(
    r"\b(?:dazu|darauf|darüber|daneben)|servier|reichen|anricht|garnier|geniess|genieß",
    re.IGNORECASE,
)
#: Nobody makes these for one dish, whatever the list has: flour and tofu are no soy sauce.
NEVER_MADE_RE = re.compile(
    r"^(?:(?:soja|shoyu|austern?|fisch|hoisin|worcester(?:shire)?|sriracha|tabasco)(?:sauce|sosse)"
    r"|(?:miso|krabben|garnelen|shrimp|crevetten|sojabohnen)paste|fischfond)$"
)
#: Bought unless a sentence tells how it is made: the word alone says nothing.
BOUGHT_UNLESS_MADE_RE = re.compile(
    r"^(?:\w*blaetterteig|bruehe|bouillon|\w*(?:bruehe|bouillon|fond))$"
)
FOR_IT_RE = re.compile(rf"\bfür\s+(?:die|den|das|eine?n?)\s+{_ADJECTIVES}$", re.IGNORECASE)
PREPARED_RE = re.compile(
    r"^[^,]{0,60}\b(?:zu(?:zu)?bereite|her(?:zu)?stelle|an(?:zu)?setze|angesetzt|an(?:zu)?rühre|selbst\s|selber\s)",
    re.IGNORECASE,
)
#: "Erdnusspfanne", "Bohnentopf": a dish named after what it is cooked in.
#: "Erdnusseintopf" is no "Erdnussein" in a pot.
PAN_DISH_RE = re.compile(r"(?<=\w{3})(?:pfanne|pfaennchen|eintopf|eintoepfchen|topf|toepfchen)$")
#: "Erdnusskerne" are the "Erdnüsse".
KERNELS_RE = re.compile(r"(?<=\w{3})(?:kerne?n?|haelften?)$")
#: Noodles are a food of their own, whatever else of the list holds wheat.
_NOODLES = (
    r"nudeln?|spaghetti(?:ni)?|tagliatelle|tagliolini|linguine|fettuccine|pappardelle|penne|rigatoni|fusilli"
    r"|farfalle|maccheroni|makkaroni|magronen|hoernli|bucatini|conchiglie|orecchiette|fideli|ditalini"
    r"|capellini|casarecce|gemelli|mafaldine|strozzapreti|trofie|orzo|kritharaki|tortellini|tortelloni"
    r"|cappelletti|cannelloni|ramen|udon|soba|somen|spirelli|tortiglioni|reginette|cavatelli|paccheri|risoni"
    r"|mueschel[in]?|pasta|teigwaren?"
)
NOODLE_RE = re.compile(rf"(?:{_NOODLES}|^mie)$")
#: What a dough is made of. "Mehligkochend" is no flour, and breadcrumbs only coat.
FLOUR_RE = re.compile(r"(?<!panier)(?:mehl(?:mischung|mix|e?s)?|griess(?:es)?|teig(?:e?s)?)$")
#: Fewer grams bind a sauce or dust a board.
DOUGH_GRAMS = 80
#: These come from the shop as often as from the oven.
BREAD_RE = re.compile(r"(?:brote?n?s?|broetli|broetchen|tortillas?|fladen|zopf|pizza)$")
#: "Gewürzbutter" as a heading is made of the butter in the list.
SPICED_RE = re.compile(r"^(?:gewuerz|kraeuter|knoblauch|zitronen|chili)butter$")
#: Nothing but the eggs of the list.
EGG_DISHES_AND_PARTS = frozenset({
    "eiweiss", "eiweisse", "eigelb", "eigelbe", "eidotter", "eischnee", "eiklar", "spiegelei",
    "spiegeleier", "spiegeleiern", "ruehrei", "ruehreier",
})  # fmt: skip
#: The Spanish omelette, not the flatbread.
SPANISH_OMELETTE_RE = re.compile(r"\btortilla\s+(?:de|espa)", re.IGNORECASE)
#: "Milchreis" is a kind of rice, whatever milk it is cooked in.
NOT_OF_ITS_FIRST_WORD_RE = re.compile(r"^(?:milchreis|butternut|fleischtomate|eierschwa)")

#: Shapes and cuts: "Brotscheiben" is bread, and "Chilischote" of the list a chili.
CUT_RE = re.compile(
    r"(?<=\w{3})(?<!^eis)(?:scheiben?|tranchen?|stuecke?n?|stueckchen|wuerfel[in]?|wuerfeli|wuerfelchen|streifen|ringe?n?|roeschen"
    r"|stangen?|haelften?|rondellen|raspeln?|spalten?|schnitze?n?|blaetter[n]?|kugeln?|mulden?|inneres|deckel|boeden"
    r"|boden|seiten?|schoten?|zehen?|filets?|kolben|koerner[n]?)$"
)

#: What a recipe calls by a plainer name than its list: the stand-in or the sort. Only these:
#: a word may end in another food without being one ("Muskatnuss", "Kokosmilch", "Erdnussbutter").
_PLANT = r"(?:pflanzen|hafer|soja|mandel|reis|hanf|erbsen|cashew|dinkel|lupinen)"
_SHRIMPS = r"(?:krabben|garnelen|shrimp|crevetten)"
#: Sauces known by their name alone.
_BY_NAME = ("hoisin", "sriracha", "tabasco")
CALLED = [
    (re.compile(called), re.compile(listed))
    for called, listed in (
        (r"^mehl$", r"mehl(?:mischung|mix)?$"),
        (r"^griess$", r"griess$"),
        (
            r"^(?:nudeln?|pasta|spaghetti|linguine|fettuccine|lasagne\w*)$",
            r"nudeln?$|^(?:kon[jy]a[ck]|shirataki)",
        ),
        # The general words are whatever noodles the list has, gluten-free ones too.
        (r"^(?:nudeln?|pasta|teigwaren?)$", rf"(?:{_NOODLES}|ravioli|^mie|^lasagne\w*)$"),
        (r"^sojas(?:auce|osse)$", r"^(?:soja|shoyu)s(?:auce|osse)$|^(?:tamari|shoyu)$"),
        # Bought sauces and pastes under their other spellings.
        (r"^miso(?:paste)?$", r"^miso(?:paste)?$"),
        (r"^worcester(?:shire)?(?:sauce|sosse)?$", r"^worcester(?:shire)?(?:sauce|sosse)?$"),
        *(
            (rf"^{name}(?:sauce|sosse){bare}$", rf"^{name}(?:sauce|sosse){bare}$")
            for name, bare in (("fisch", ""), ("austern?", ""), *((n, "?") for n in _BY_NAME))
        ),
        (rf"^{_SHRIMPS}paste$", rf"^{_SHRIMPS}paste$"),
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
            # To the end of the word: "Raclettekartoffeln" and "Fetagewürz" are no cheese.
            r"(?:kaese|parmesan|gouda|emmentaler|gruyere|feta|mozzarella|ricotta|cheddar|camembert"
            r"|halloumi|sbrinz|pecorino|raclette|edamer|appenzeller|manchego|burrata|mascarpone)s?$",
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
