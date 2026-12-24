"""Suspended compounds: "Gemüse-/Hühnerbrühe" written out as "Gemüsebrühe/Hühnerbrühe".

German shares the last part of two compounds and leaves a hyphen behind. Read as written, the
first food is lost or wrong ("Weiß-" is no wine, "Rinder-" no broth). Where a compound splits
cannot be guessed from its letters ("Schwein" ends in "wein"), so only listed heads are read.
"Zitronen- und Orangensaft" is written out as two juices; "Salz- und Pfeffermischung" names one
product and stays as it is, because a mix is no listed head.

Two colours share their noun the same way: "gelbe und rote Peperoni".
"""

from __future__ import annotations

import re

from daolicious_ingest.describing_words import BEFORE_A_NOUN, DEGREE

# The shared last parts, longest first: "Rinder-/Schweinehackfleisch" shares "hackfleisch",
# "Rot-/Weissweinessig" shares "weinessig", not "essig". A head that is itself a compound and
# names another food than its last part belongs here too ("dicksaft" is no "saft").
_HEAD_WORDS = """
    brühe brühwürfel bouillon fond suppe wein weinessig essig saft sirup wasser likör öl
    dicksaft kraftbrühe schmalz fett butter margarine milch buttermilch kondensmilch
    rahm sauerrahm sahne joghurt jogurt quark käse frischkäse hartkäse weichkäse leberkäse
    mehl vollkornmehl stärke griess grieß flocken kleie teig sauerteig hefeteig blätterteig
    brot brötchen vollkornbrot toastbrot knäckebrot tortilla tortillas nudeln vollkornnudeln
    zucker honig konfitüre marmelade gelee schokolade kuvertüre salz pfeffer senf
    fleisch hackfleisch trockenfleisch gehacktes hack
    filet filets brust brustfilet brustfilets keulen
    schnitzel schinken rohschinken speck wurst würstchen
    bratwurst leberwurst blutwurst trockenwurst fleischwurst
    kohl salat zwiebel zwiebeln bohnen linsen erbsen kartoffeln tomaten kürbis melone pilze
    beeren kirschen nüsse kerne körner samen sprossen schale schalen abrieb
    mark mus hummus bier weizenbier sauce soße sosse
    pulver milchpulver brühpulver brühepulver bouillonpulver suppenpulver
    saucenpulver soßenpulver sossenpulver puddingpulver proteinpulver eiweisspulver eiweißpulver
"""
_HEADS = sorted(_HEAD_WORDS.split(), key=len, reverse=True)
# Words that end like a head but are another word: "Rind-/Schwein" is no "Rindwein".
_NOT_A_COMPOUND = ("schwein", "alkohol")
# Only a kind of milk shares "milchpulver"; "Kakao- oder Magermilchpulver" starts with cocoa
# powder, which has no milk.
_MILK_KINDS = (
    *("voll", "mager", "halbfett", "butter", "kuh", "ziegen", "schaf", "schafs", "stuten"),
    *("kokos", "soja", "mandel", "hafer", "reis"),
)
# In front of these the food decides what the product is: "Tomatenrahmsoße" shares "rahmsoße",
# because "Pilzsoße" would pass for a sauce without milk. Everything from the first such food on
# is shared, so that no word between it and the head can hide it ("Kräuterfrischkäsecremesoße").
_MADE_WITH = ("sauce", "soße", "sosse", "suppe", "pulver", "likör")
_KEPT_FOODS = (
    *("rahm", "sahne", "obers", "creme", "butter", "käse", "joghurt", "jogurt", "quark"),
    *(
        "milch",
        "schmand",
        "mascarpone",
        "ricotta",
        "mozzarella",
        "topfen",
        "skyr",
        "kefir",
        "molke",
    ),
    *("cremefraiche", "nidel", "ghee", "burrata", "feta", "halloumi", "labneh", "ziger", "paneer"),
    *("parmesan", "parmigiano", "pecorino", "grana", "sbrinz", "gruyère", "gruyere", "greyerzer"),
    *("vacherin", "manchego", "gouda", "emmentaler", "edamer", "cheddar", "camembert", "brie"),
    *("raclette", "appenzeller", "tilsiter", "fontina", "taleggio", "provolone", "scamorza"),
    *("reblochon", "gorgonzola", "roquefort", "kaese", "kase"),
    *("bechamel", "hollandaise", "bearnaise"),
)
# Foods of their own that end like one above; "Pilz-/Buttermilchsauce" has no plain milk.
_KEPT_WHOLE = (
    "buttermilch",
    "kondensmilch",
    "sauerrahm",
    "frischkäse",
    "schmelzkäse",
    "hüttenkäse",
)
_DAIRY = (*_KEPT_WHOLE, *_KEPT_FOODS)
# The same for what else people avoid: "Honig-/Dillsenfsauce" shares the mustard.
_KEPT_FOR_OTHERS = (
    *("senf", "tomaten", "tomate", "bier", "mayonnaise", "sesam", "tahini"),
    *("erdnuss", "haselnuss", "walnuss", "cashew", "mandel", "pistazien"),
    *("thunfisch", "lachs", "sardellen", "krabben", "garnelen"),
)
_KEPT_RE = re.compile("|".join(sorted((*_DAIRY, *_KEPT_FOR_OTHERS), key=len, reverse=True)))
# Behind these the dairy word names a plant product: "Curry-/Kokosmilchsauce" shares "sauce",
# because a "Currymilchsauce" would hold a milk nobody wrote. An oat or coconut cream soup
# ("Haferrahmsuppe") is made with cream. Only what the knowledge base reads as free of milk
# stands here, else the first food would pass for the one without milk.
_PLANTS_IN_FRONT_OF = {
    "milch": (
        *("kokos", "kokosnuss", "soja", "cashew", "pflanzen", "hafer", "reis", "dinkel", "hanf"),
        *("erbsen", "mandel", "nuss"),
    ),
    "sahne": ("kokos", "soja", "pflanzen", "hafer"),
    "obers": ("kokos", "soja", "pflanzen", "hafer", "reis"),
    "creme": ("kokos", "kokosnuss", "soja", "cashew", "pflanzen"),
    "butter": ("cashew", "pflanzen", "mandel", "erdnuss", "haselnuss", "kakao", "shea"),
    "joghurt": ("kokos", "soja"),
    "jogurt": ("kokos", "soja"),
    "käse": ("pflanzen",),
    "frischkäse": ("pflanzen",),
    "quark": ("pflanzen",),
}
# Only a kind of wine shares it: "Fisch-/Weissweinsauce" starts with a fish sauce, and
# "Fischweinsauce" would read as pork ("schwein").
_WINE_KINDS = (
    *("rot", "weiss", "weiß", "port", "süss", "süß", "schaum", "perl", "glüh", "reis"),
    *("brannt", "dessert"),
)
# Wines by name share "weinessig" too: "Sherry-/Weissweinessig". A sauce made with one is a
# "Sherrysauce".
_NAMED_WINES = (
    *("sherry", "champagner", "prosecco", "sekt", "cava", "marsala", "madeira", "malaga"),
    *("burgunder", "bordeaux", "chianti", "merlot", "riesling", "chardonnay"),
)
# Neither is a wine, and both would read as pork; "Kirschwein" is one.
_NO_WINES = ("fisch", "hirsch")
# No juice is made of these: "Wein- oder Traubensaft" names the wine, a "Weinsaft" hides it.
_NO_JUICES = ("wein", "bier", "sekt")
# These have a powder of their own: "Back- und Vanillepuddingpulver" starts with baking powder.
_OWN_POWDERS = (
    *("back", "kakao", "kaffee", "espresso", "curry", "chili", "paprika", "senf"),
    *("ingwer", "kurkuma", "knoblauch", "zimt"),
)
_SHARED_POWDERS = ("proteinpulver", "eiweisspulver", "eiweißpulver")
# Without "nuss" these name no nut: "Hasel- und Walnussmehl" is hazelnut meal, and "Haselmehl"
# would pass for a flour. "Mandel-" or "Kokos-" stand on their own.
_NUT_STEMS = ("hasel", "wal", "baum", "erd", "para", "pekan", "pecan", "macadamia")
# These mean the nut whatever follows: "Hasel- und Mandelkerne".
_ALWAYS_NUTS = ("hasel", "wal", "para")
# These mean the nut only in front of what is made of nuts: "Erd- und Himbeeren" are strawberries.
_OFTEN_NUTS = ("erd", "baum")
_NUT_PRODUCTS = ("mehl", "butter", "mus", "kerne", "öl", "milch")
# The same for berries, whatever is made of them: "Erd- und Himbeermus" is strawberry mus.
_BERRY_STEMS = (
    *("erd", "him", "brom", "heidel", "blau", "johannis", "stachel", "preisel", "maul", "moos"),
)
_BERRY_PART_RE = re.compile(r"(?<=\w)beer")
_NUT_PART_RE = re.compile(r"(?<=\w)n(?:u|ü|ue)(?:ss|ß)")
# These name one pulse whatever they lean on: "Kidney- und Kichererbsen" are beans and chickpeas,
# and "Kidneyerbsen" would lose the bean.
_PULSES = {"kicher": "erbsen", "kidney": "bohnen"}
# These do so only next to another pulse: "Mungo- und Kichererbsen", "Zucker- und Buschbohnen".
_PULSES_NEXT_TO_PULSES = {
    **dict.fromkeys(("busch", "wachs", "prinzess", "schnitt", "brech"), "bohnen"),
    **dict.fromkeys(("soja", "mungo", "sau", "acker", "feuer", "käfer", "riesen"), "bohnen"),
    **dict.fromkeys(("borlotti", "cannellini", "pinto", "adzuki", "azuki"), "bohnen"),
    "zucker": "erbsen",
}
# What is made of pulses keeps the head: "Kicher- und Kidneybohnenmus" is chickpea mus.
_PULSE_PRODUCTS = ("mehl", "mus", "hummus", "nudeln", "sprossen", "suppe", "salat")
# A word that ends in one of these before the listed head has a longer, unlisted head
# ("Lammdörrfleisch" shares "dörrfleisch"): sharing only "fleisch" would name another food.
_LONGER_HEAD = (
    *("trocken", "dörr", "räucher", "koch", "brat", "roh", "leber", "blut", "streich"),
    *("schmelz", "hart", "weich", "sauer", "dick", "kondens", "kraft"),
    *("blätter", "hefe", "mürbe", "vollkorn", "toast", "knäcke"),
)
_MIN_STEM = 3
# Four letters, so "Kirsch-" does not look like the start of "schokolade".
_MIN_OVERLAP = 4

# Any case: a line typed small or in capitals leaves out the same part. Listed heads keep other
# hyphens out.
_STEM = r"[a-zäöüß]{3,}"
# No dash behind a space: "Wein - oder Traubensaft" names the wine, not a "Weinsaft".
_HYPHEN = r"[-\u2010\u2011\u2013\u2212]"
# Also in front of another food ("Kicher- und grüne Erbsen") and behind a stray space: the stem
# alone is no word of its own, so nothing else can be meant.
_LONE_PULSE_RE = re.compile(
    rf"(?<![\w-])(?P<stem>{'|'.join(_PULSES)})\s?{_HYPHEN}"
    r"(?=\s*(?:[,/&]|(?:und|oder|bzw|beziehungsweise|sowie)\b|u\.|$))",
    re.IGNORECASE,
)
# "Nuss- und glutenfreies Vollkornbrot": the first word leaves out "frei", so it names no nut bread.
_SHARED_ENDING = r"[a-zäöüß]*(?:frei|fettarm)"
_SUSPENDED_RE = re.compile(
    rf"(?:(?<![\w-])|(?<=\bbio-))(?P<stems>{_STEM}{_HYPHEN}(?:\s*[,/]\s*{_STEM}{_HYPHEN}){{0,8}})"
    r"(?P<joiner>\s*/\s*|\s*&\s*|\s*(?:oder|bzw\.?|beziehungsweise|und(?:\s*/\s*oder)?)\s+)"
    rf"(?P<describing>(?:(?:{DEGREE}\s+)?(?!{_SHARED_ENDING}){BEFORE_A_NOUN}\s+){{0,3}})"
    rf"(?P<last>[a-zäöüß]{{2,}}(?:-[a-zäöüß]{{2,}})?)(?![\w-])",
    re.IGNORECASE,
)
_AND = ("und", "&")
_STEM_SPLIT_RE = re.compile(r"\s*[,/]\s*")

_COLOUR = r"(?:rot|gelb|gr(?:ü|ue)n|schwarz|wei(?:ß|ss)|braun|blau|orang|hell|dunkl)(?:e|er|es|en)"
_COLOURS_RE = re.compile(
    rf"^(?P<first>{_COLOUR}(?:\s*,\s*{_COLOUR})*)\s+(?:und|&)\s+(?P<last>{_COLOUR})"
    r"\s+(?P<noun>[A-ZÄÖÜ][\w-]+)(?![\w-])(?!\s*(?:/|(?:oder|bzw|beziehungsweise)\b))"
)


def write_out_colours(text: str) -> str:
    """Give each colour the noun: "gelbe und rote Peperoni" -> "gelbe Peperoni und rote Peperoni".

    The knowledge base rates both foods of such a line; "gelbe" alone is none it knows, and
    white and dark chocolate do not carry the same.
    """
    match = _COLOURS_RE.match(text)
    if match is None:
        return text
    colours = [*re.split(r"\s*,\s*", match["first"]), match["last"]]
    return " und ".join(f"{c} {match['noun']}" for c in colours) + text[match.end() :]


def write_out(text: str) -> str:
    """Give every suspended word in *text* the last part it shares with the word it leans on.

    "Rinder-, Gemüse- oder Hühnerbrühe" -> "Rinderbrühe oder Gemüsebrühe oder Hühnerbrühe".
    Between two foods the slash or "bzw." stays, so the choice is joined like one between
    whole words. A longer list takes "oder" (or "und") throughout: the comma rule would drop the
    rest, and mixed joiners would stay glued. An unlisted head changes nothing, except behind
    "Kicher-" and "Kidney-".
    """
    written = _SUSPENDED_RE.sub(_write_out_match, text)
    return _LONE_PULSE_RE.sub(lambda m: m["stem"] + _PULSES[m["stem"].lower()], written)


def _write_out_match(match: re.Match[str]) -> str:
    stems = [piece[:-1] for piece in _STEM_SPLIT_RE.split(match["stems"])]
    joiner = match["joiner"]
    # Without a capital the parser takes neither side of a slash for a food of its own.
    typed_small = match[0].islower() and joiner.strip() not in _AND
    # Nor does it see "bzw. sehr fein gemahlenes" as a choice.
    described = bool(match["describing"])
    if len(stems) > 1 or typed_small or described or "oder" in joiner.lower():
        joiner = " und " if joiner.strip().lower() in _AND else " oder "
    elif joiner.strip() != "/":
        # "Vollkorn-und Mandelmehl": the hyphen separated them, the written word does not.
        joiner = f" {joiner.strip()} "
    written = ""
    for stem in stems:
        head = _pulse_before(stem, match["last"]) or _shared_head(stem, match["last"])
        if head is None:
            return match[0]
        written += f"{stem}{head}{joiner}"
    return written + match["describing"] + match["last"]


def _pulse_before(stem: str, last: str) -> str | None:
    """The pulse *stem* leaves out, with what is made of it: "erbsenmehl" behind "Kicher-"."""
    word = last.lower()
    if pulse := _PULSES.get(stem.lower()):
        return pulse + next((made for made in _PULSE_PRODUCTS if word.endswith(made)), "")
    if word.endswith(("bohnen", "erbsen")):
        return _PULSES_NEXT_TO_PULSES.get(stem.lower())
    return None


def _shared_head(stem: str, last: str) -> str | None:
    """The listed head *last* ends in, without what *stem* already carries of it.

    "Rotwein-/Weissweinessig" shares "essig", because "Rotwein" already ends in the "wein"
    of "weinessig". The first part of a nut or berry shares everything from "nuss" or "beer"
    on, listed or not.
    """
    word = last.lower()
    if word.endswith(_NOT_A_COMPOUND):
        return None
    for stems, part_re in ((_BERRY_STEMS, _BERRY_PART_RE), (_NUT_STEMS, _NUT_PART_RE)):
        part = part_re.search(word)
        if part and stem.lower() in stems:
            return word[part.start() :]
    for head in _HEADS:
        rest = word.removesuffix(head).rstrip("-")
        if rest == word or len(rest) < _MIN_STEM or _overlaps(stem, head):
            continue
        if head == "weinessig" and stem.lower() not in (*_WINE_KINDS, *_NAMED_WINES):
            continue
        if head.endswith("pulver") and _shares_only_powder(stem, head):
            return _nut_before(stem, "pulver") + "pulver"
        # "Blut-/Leberwurst": "leber" alone is the word's own first part, not a longer head.
        unlisted = rest.endswith(_LONGER_HEAD) and rest not in _LONGER_HEAD
        no_wine = head == "wein" and stem.lower() in _NO_WINES
        no_juice = head == "saft" and stem.lower().endswith(_NO_JUICES)
        if unlisted or no_wine or no_juice:
            return None
        return _nut_before(stem, head) + _kept_food(stem, rest, head) + head
    return None


def _shares_only_powder(stem: str, head: str) -> bool:
    if head == "milchpulver":
        return stem.lower() not in _MILK_KINDS
    return head not in _SHARED_POWDERS and stem.lower() in _OWN_POWDERS


def _nut_before(stem: str, head: str) -> str:
    """The "nuss" that "Hasel-" leaves out and *head* does not have."""
    is_nut = stem.lower() in _ALWAYS_NUTS or (stem.lower() in _OFTEN_NUTS and head in _NUT_PRODUCTS)
    return "nuss" if is_nut else ""


def _kept_food(stem: str, rest: str, head: str) -> str:
    """The food in front of *head* that both compounds share: "rahm" of "tomatenrahm|sauce".

    None in "Rahmsauce" itself: there it is the word's own first part. "Soja-" always means soy
    sauce, whose wheat a "Sojarahmsauce" would hide.
    """
    first = stem.lower()
    if head not in _MADE_WITH or first == "soja":
        return ""
    for match in _KEPT_RE.finditer(rest):
        if _is_own_first_part(match, rest) or _is_plant_product(match, rest):
            continue
        # "Milch-/Magermilchpulver": the first word already has it.
        return rest[match.end() if first.endswith(match[0]) else match.start() :]
    return "wein" if rest.endswith("wein") and first in _WINE_KINDS else ""


def _is_own_first_part(match: re.Match[str], rest: str) -> bool:
    """Whether the food opens the last word, so that the first word has another in its place.

    "Käsecreme" and "Buttermilch" are one food and shared whole: a "Pilzcremesauce" would pass
    for a sauce without milk.
    """
    if match.start() >= _MIN_STEM:
        return False
    behind = rest[match.end() :]
    is_whole = match[0] in _KEPT_WHOLE and not behind
    return not (is_whole or (match[0] in _DAIRY and behind == "creme"))


def _is_plant_product(match: re.Match[str], rest: str) -> bool:
    return rest[: match.start()].endswith(_PLANTS_IN_FRONT_OF.get(match[0], ()))


def _overlaps(stem: str, head: str) -> bool:
    return any(
        stem.lower().endswith(head[:length]) for length in range(_MIN_OVERLAP, len(head) + 1)
    )
