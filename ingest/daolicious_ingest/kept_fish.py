"""Smoked, cured, salted and dried fish: which fish it can be, and when salt is only seasoning."""

import re

_FISH_CUTS = ("", "filet", "filets", "seite", "seiten", "scheiben", "rücken")


def fish_with_cuts(names: tuple[str, ...], entry: str) -> dict[str, str]:
    """The fish, its plural and its cuts under one entry."""
    return {f"{name}{cut}": entry for name in names for cut in _FISH_CUTS}


#: Fish as a name ends, with the ending an adjective takes in front of it. "Tintenfisch" is none.
FISH_ENDINGS: tuple[tuple[str, str], ...] = (
    *((name, "er") for name in (
        "lachs", "saibling", "zander", "heilbutt", "steinbutt", "kabeljau", "dorsch", "barsch",
        "thunfisch", "thon", "schellfisch", "butterfisch", "schwertfisch", "weissfisch",
        "weißfisch", "süsswasserfisch", "süßwasserfisch", "meerfisch",
        "aal", "hering", "stör", "hecht",
        "karpfen", "wels", "waller", "pangasius", "seeteufel", "skrei", "tilapia",
        "pollack", "pollock", "wittling", "steinbeißer", "steinbeisser", "seewolf", "merlan",
        "knurrhahn", "drachenkopf", "snapper", "schnapper", "goldbutt", "glattbutt", "bonito",
        "marlin", "rochen", "leng", "lumb", "hoki", "huchen", "stint", "hai", "döbel", "rapfen",
        "barramundi", "escolar", "kretzer", "fogosch", "sterlet",
    )),
    *((name, "e") for name in (
        "forelle", "makrele", "felchen", "renke", "maräne", "äsche", "sardine", "sardelle",
        "sprotte", "scholle", "seezunge", "dorade", "egli", "flunder", "brasse", "rotzunge",
        "hundszunge", "limande", "kliesche", "meerbarbe", "rotbarbe", "flussbarbe",
        "streifenbarbe", "reinanke", "schleie", "quappe", "aalrutte", "trüsche", "brosme",
        "brachse", "brachsme", "brachme", "plötze", "karausche", "lodde", "rotauge",
    )),
)  # fmt: skip
# "Räucherlachs (geräuchert)" and "Salzhering, gesalzen" say it already.
_KEPT_IN_NAME_RE = re.compile(r"r(?:ä|ae)ucher|rauch|salz|beiz|grav")
_FISH_METHODS = frozenset({"geräuchert", "gebeizt", "gesalzen", "getrocknet", "gedörrt"})
KEPT_FISH_WORDS = frozenset(
    f"{method}{ending}" for method in _FISH_METHODS for ending in ("e", "er")
)
# "Soja-Lachs", "Karottenlachs": no fish is smoked there.
_PLANT_FISH_RE = re.compile(
    r"(?:vegan|veggie|soja|tofu|seitan|karotten|m(?:ö|oe)hren|r(?:ü|ue)bli|pflanzen)-?"
)
# Fish by another name, which no smoked or salted fish is called after: already kept ("Bückling"),
# foreign, or roe. As a whole word ("Lotte", not "Schalotten"), or with an "s" behind it.
_OTHER_FISH = frozenset({
    "bückling", "bueckling", "matjes", "rollmops", "butt", "barbe", "anchovi", "anchovis",
    "kaviar", "rogen", "bottarga", "tarama", "tuna", "tonno", "lingcod", "bass", "gravlax",
    "gravadlax", "lax", "lox", "mahi", "mahimahi", "loup", "lieu", "colin", "lotte",
    "rouget", "omble", "raie", "branzino", "baccala", "bacalao", "merluza", "merluzzo",
    "merlu", "morue", "cabillaud", "baudroie", "turbot", "daurade", "saumon", "truite",
    "poisson", "maquereau", "maquereaux", "anchois", "hareng", "espadon", "brochet",
    "sandre", "perche", "anguille", "caviar", "salmon", "trout", "haddock", "mackerel",
    "herring", "anchovy", "anchovies", "halibut", "plaice", "flounder", "cod", "hake",
    "saithe", "coley", "pike", "perch", "carp", "eel", "bream", "mullet", "whiting",
    "sprat", "kipper", "pilchard", "sole", "seabass", "seabream", "cobia", "grouper",
    "conger", "kingklip", "aitel", "hamachi", "hiramasa", "unagi", "tobiko", "ikura",
    "masago", "eglefin", "aiglefin", "fletan", "carrelet", "taramosalata", "whitebait",
    "albacore", "rollmöpse", "schillerlocke", "schillerlocken", "mahi-mahi",
})  # fmt: skip
_LONG_NAME = 6
_BY_ANOTHER_NAME = (*(name for name in _OTHER_FISH if len(name) >= _LONG_NAME), "tuna")
# "Fischbällchen", "Speisefisch", "rockfish": long enough to be found inside another word.
_FISH_IN_NAME_RE = re.compile(
    r"fisch|fish|(?<!f)lachs|forelle|hering|makrele|sardin|sardell|kabeljau|dorsch|surimi"
)
# They only sound like a fish ("hai", "rochen", "goldbutt", "felchen").
_NO_FISH_RE = re.compile(
    r"thai|haiti|haine?\b|\w*(?:b|sp)rochen|wels(?:h|ch)|goldbutter|turbotom|brochettes?\b|schleier"
    r"|lengua\b|salmon(?:ell|berr)|\w*(?:krapfen|wäsche|waffelchen|würfelchen)|\w*brosmen\b"
)
_KEPT_IN_FRONT_RE = re.compile(r"(?:r(?:ä|ae)ucher|rauch|salz|brat|fluss|see|meer(?:es)?)-?(?=\w)")
_FISH_CUT_RE = re.compile(r"(?:-?(?:filets?|seiten?|scheiben?|rücken|steaks?|stücke?|loins?))?$")


def kept_fish(food: str, method: str) -> str | None:
    """ "Saiblingsfilets" and "gesalzen" as "gesalzener saibling"; None for any other food."""
    if method not in _FISH_METHODS or _KEPT_IN_NAME_RE.match(food) or _PLANT_FISH_RE.match(food):
        return None
    whole = _FISH_CUT_RE.sub("", food, count=1)
    for name in (whole, whole[:-1], whole[:-2]):
        for fish, ending in FISH_ENDINGS:
            if name.endswith(fish) and whole[len(name) :] in ("", "e", "n", "en", "s"):
                return f"{method}{ending} {name}"
    return None


def is_fish_name(food: str) -> bool:
    """Whether one word (lower case) is a fish of the list, or fish as such."""
    return food in ("fisch", "fische") or food.endswith(tuple(fish for fish, _ in FISH_ENDINGS))


def names_fish(word: str) -> bool:
    """Whether one word (lower case) names fish or a food made of it.

    "forellen", "fischfilets", "lachswürfel", "hechtklößchen", "bücklingsfilets".
    """
    if _NO_FISH_RE.match(word) or _PLANT_FISH_RE.match(word):
        return False
    whole = _FISH_CUT_RE.sub("", word, count=1)
    if _FISH_IN_NAME_RE.search(word) or not _OTHER_FISH.isdisjoint(
        (whole, whole.removesuffix("s"))
    ):
        return True
    if any(is_fish_name(whole.removesuffix(ending)) for ending in ("", "e", "n", "en", "s")):
        return True
    fish = tuple(name for name, _ in FISH_ENDINGS) + COALFISH + _BY_ANOTHER_NAME
    return word.startswith(fish) or _KEPT_IN_FRONT_RE.sub("", word, count=1).startswith(fish)


# With a word in front "Köhler" may be a brand, so the kept fish goes by its trade name.
COALFISH = ("köhler", "koehler")


# One step of a note that seasons: "gepfeffert", "kräftig gewürzt", "mit Salz und Pfeffer gewürzt".
# Case tells it from the next food ("Kartoffeln gewürzt").
_SEASONING_STEP_RE = re.compile(
    r"(?:^|[,;/&+]|\bund\b|\bu\.)\s*(?:(?!(?:nicht|mit)\b)[a-zäöüß]+\s+)*(?:mit\s+[^,;]+\s)?"
    r"[Gg]e(?:pfeffer|würz|wuerz)t(?![^\W\d_])"
)
_PEPPER_RE = re.compile(r"\bpfeffer\b", re.IGNORECASE)
_LEFT_OUT_RE = re.compile(r"\b(?:ohne|kein\w*|nicht)\b[^,;]*", re.IGNORECASE)

# The dish goes on after the salt, unless the salt is soaked out first: that is done to salted fish.
_SOAKED_RE = re.compile(r"\b(?:gew(?:ä|ae)ssert|entsalzt|eingeweicht)\b", re.IGNORECASE)
_COOKED_RE = re.compile(
    r"\b(?:(?:an|kurz|scharf)?gebraten|gebacken|(?:ü|ue)berbacken|gegrillt|grilliert|frittiert|gegart"
    r"|ged(?:ü|ue)nstet|ged(?:ä|ae)mpft|pochiert|(?:be)?mehliert|paniert|gewendet|gew(?:ä|ae)lzt"
    r"|betr(?:ä|ae)ufelt|bestreut|best(?:ä|ae)ubt|bestrichen)\b",
    re.IGNORECASE,
)
_IN_CAPITALS_RE = re.compile(r"\b[A-ZÄÖÜ]{2,}\b")


def is_seasoned_or_cooked(note: str) -> bool:
    """Whether a note names pepper, spice or a cooking step: salt next to it is what the cook
    adds, no curing."""
    note = _IN_CAPITALS_RE.sub(lambda word: word[0].lower(), note)
    said = _LEFT_OUT_RE.sub("", note)
    return (
        _SEASONING_STEP_RE.search(note) is not None
        or _PEPPER_RE.search(said) is not None
        or (_COOKED_RE.search(said) is not None and _SOAKED_RE.search(said) is None)
    )
