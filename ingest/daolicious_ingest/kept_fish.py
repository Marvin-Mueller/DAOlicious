"""Smoked, cured and salted fish: the fish it can be said of, and when salt is only seasoning."""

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
_FISH_METHODS = frozenset({"geräuchert", "gebeizt", "gesalzen"})
KEPT_FISH_WORDS = frozenset(
    f"{method}{ending}" for method in _FISH_METHODS for ending in ("e", "er")
)
# "Soja-Lachs", "Karottenlachs": no fish is smoked there.
_PLANT_FISH_RE = re.compile(
    r"(?:vegan|veggie|soja|tofu|seitan|karotten|m(?:ö|oe)hren|r(?:ü|ue)bli|pflanzen)-?"
)
# "Fischbällchen", "Speisefisch": long enough never to be a part of another word.
_FISH_IN_NAME_RE = re.compile(
    r"fisch|lachs|forelle|hering|makrele|sardin|sardell|kabeljau|dorsch|surimi"
)
# They only end like a fish ("hai", "rochen").
_NO_FISH = frozenset({"thai", "gebrochen", "gebrochene", "gebrochenen", "gebrochener"})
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
    """Whether one word (lower case) names fish: "forellen", "fischfilets", "lachswürfel"."""
    if word in _NO_FISH or _PLANT_FISH_RE.match(word):
        return False
    if word in COALFISH or _FISH_IN_NAME_RE.search(word):
        return True
    whole = _FISH_CUT_RE.sub("", word, count=1)
    return any(is_fish_name(whole.removesuffix(ending)) for ending in ("", "e", "n", "en", "s"))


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
